using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using ManagementScripts;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using OneUseScripts;
using ScriptHelpers;
using SettingScripts;
using SimulationScripts.Events;

namespace SelectionProtocol
{
    /// <summary>
    /// Error with an HTTP status, raised from handlers or main-thread work.
    /// </summary>
    public class ApiError : Exception
    {
        public int Status { get; }
        public ApiError(int status, string message) : base(message) { Status = status; }
    }

    /// <summary>
    /// World-level primitives: state, settings, save/load, scenario start.
    /// Logic (seasons, orchestration) lives in Python; this stays thin.
    /// </summary>
    public class WorldApi
    {
        private const int MainThreadTimeoutMs = 5000;
        private const int SaveTimeoutMs = 120000;

        private readonly Action<Action> _enqueue;

        public WorldApi(Action<Action> enqueue)
        {
            _enqueue = enqueue;
        }

        // ---- plumbing ----

        /// <summary>Run fn on the Unity main thread and return its result (or rethrow its error).</summary>
        private T OnMain<T>(Func<T> fn, int timeoutMs = MainThreadTimeoutMs)
        {
            var done = new ManualResetEventSlim(false);
            T result = default;
            Exception error = null;
            _enqueue(() =>
            {
                try { result = fn(); }
                catch (Exception ex) { error = ex; }
                finally { done.Set(); }
            });
            if (!done.Wait(timeoutMs))
                throw new ApiError(504, "Timeout waiting for main thread");
            if (error is ApiError) throw error;
            if (error != null) throw new ApiError(500, error.GetType().Name + ": " + error.Message);
            return result;
        }

        private static void RequireSim()
        {
            if (!GameManager.isSim)
                throw new ApiError(409, $"Not in simulation (active scene: {GameManager.activeScene})");
        }

        private static JObject ReadBody(HttpListenerRequest request)
        {
            string body;
            using (var reader = new StreamReader(request.InputStream, Encoding.UTF8))
                body = reader.ReadToEnd();
            if (string.IsNullOrWhiteSpace(body))
                throw new ApiError(400, "Missing JSON body");
            try { return JObject.Parse(body); }
            catch (JsonException ex) { throw new ApiError(400, "Invalid JSON: " + ex.Message); }
        }

        private static string RequireString(JObject body, string key)
        {
            var s = body[key]?.Type == JTokenType.String ? (string)body[key] : null;
            if (string.IsNullOrEmpty(s)) throw new ApiError(400, $"Missing string '{key}'");
            return s;
        }

        private static string RequireExistingZip(JObject body)
        {
            var path = RequireString(body, "path");
            if (!Path.IsPathRooted(path)) throw new ApiError(400, $"Path must be absolute: {path}");
            if (!File.Exists(path)) throw new ApiError(404, $"File not found: {path}");
            return path;
        }

        /// <summary>Route entry point: runs handler, writes JSON or error JSON.</summary>
        public static void Respond(HttpListenerResponse response, Func<JToken> handler)
        {
            int status = 200;
            JToken payload;
            try
            {
                payload = handler();
            }
            catch (ApiError ex)
            {
                status = ex.Status;
                payload = new JObject { ["error"] = ex.Message };
            }
            catch (Exception ex)
            {
                status = 500;
                payload = new JObject { ["error"] = ex.GetType().Name + ": " + ex.Message };
            }
            if (status != 200) Plugin.Logger.LogWarning($"-> {status} {payload}");

            var bytes = Encoding.UTF8.GetBytes(payload.ToString(Formatting.None));
            response.StatusCode = status;
            response.ContentType = "application/json";
            response.ContentEncoding = Encoding.UTF8;
            response.ContentLength64 = bytes.Length;
            using (var output = response.OutputStream)
                output.Write(bytes, 0, bytes.Length);
        }

        // ---- settings ----

        private static ChangingSetting ResolveSetting(string key)
        {
            var setting = SettingsReferenceParser.GetSetting(key);
            if (setting == null) throw new ApiError(404, $"Unknown setting: {key}");
            return setting;
        }

        private static JObject DescribeSetting(string key, ChangingSetting setting)
        {
            var o = new JObject { ["key"] = key };
            switch (setting)
            {
                case BoolSetting b:
                    o["type"] = "bool";
                    o["value"] = b.val;
                    break;
                case INumericSetting n:
                    var (min, max) = n.GetMinMax();
                    o["type"] = "number";
                    o["value"] = n.GetValue();
                    o["min"] = min;
                    o["max"] = max;
                    o["animated"] = ScenarioSettings.animatedSettings.Contains(n);
                    break;
                default:
                    o["type"] = setting.GetType().Name;
                    break;
            }
            return o;
        }

        /// <summary>GET /settings?keys=a,b,c</summary>
        public JToken GetSettings(HttpListenerRequest request)
        {
            var keysParam = request.QueryString["keys"];
            if (string.IsNullOrEmpty(keysParam)) throw new ApiError(400, "Missing query parameter 'keys' (comma-separated)");
            var keys = keysParam.Split(',').Select(k => k.Trim()).Where(k => k.Length > 0).ToList();
            return OnMain(() =>
            {
                var result = new JObject();
                foreach (var key in keys) result[key] = DescribeSetting(key, ResolveSetting(key));
                return (JToken)result;
            });
        }

        /// <summary>POST /settings {"key": "...", "value": bool|number}. No clamping: out of range fails.</summary>
        public JToken SetSetting(HttpListenerRequest request)
        {
            var body = ReadBody(request);
            var key = RequireString(body, "key");
            var value = body["value"] ?? throw new ApiError(400, "Missing 'value'");

            return OnMain(() =>
            {
                var setting = ResolveSetting(key);
                switch (setting)
                {
                    case BoolSetting b:
                        if (value.Type != JTokenType.Boolean) throw new ApiError(400, $"{key} is bool; got {value.Type}");
                        b.SetValue((bool)value);
                        break;
                    case INumericSetting n:
                        if (value.Type != JTokenType.Float && value.Type != JTokenType.Integer)
                            throw new ApiError(400, $"{key} is number; got {value.Type}");
                        if (ScenarioSettings.animatedSettings.Contains(n))
                            throw new ApiError(409, $"{key} is driven by a settings changer; clear changers first");
                        var v = (float)value;
                        var (min, max) = n.GetMinMax();
                        if (!n.canGetOutOfBounds && (v < min || v > max))
                            throw new ApiError(400, $"{key}={v} outside [{min}, {max}]");
                        n.SetFromFloat(v);
                        break;
                    default:
                        throw new ApiError(400, $"{key} has unsupported type {setting.GetType().Name}");
                }
                Plugin.Logger.LogInfo($"Setting {key} = {value}");
                return (JToken)DescribeSetting(key, setting);
            });
        }

        /// <summary>POST /settings/changers/clear - remove all scenario settings changers (timed ramps).</summary>
        public JToken ClearChangers(HttpListenerRequest request)
        {
            return OnMain(() =>
            {
                var count = ScenarioSettings.Instance.settingsChangers.Count;
                ScenarioSettings.Instance.ClearAllSettingsChangers();
                Plugin.Logger.LogInfo($"Cleared {count} settings changers");
                return (JToken)new JObject { ["cleared"] = count };
            });
        }

        // ---- world ----

        /// <summary>GET /world/state</summary>
        public JToken GetState(HttpListenerRequest request)
        {
            return OnMain(() =>
            {
                var o = new JObject
                {
                    ["scene"] = GameManager.activeScene.ToString(),
                    ["game_name"] = SimulationManager.gameName,
                };
                if (!GameManager.isSim) return (JToken)o;

                o["paused"] = TimeController.paused;
                o["simulated_time"] = TimeKeeper.simulatedTime;
                o["bibites"] = BibiteTracker.instance.bibites.Count;
                o["eggs"] = BibiteTracker.instance.eggs.Count;
                var r = RedDeathBloomManager.safeRadius;
                o["safe_radius"] = float.IsInfinity(r) ? null : (JToken)r;
                o["settings_changers"] = new JArray(ScenarioSettings.Instance.settingsChangers.Select(c => new JObject
                {
                    ["name"] = c.changerName.val,
                    ["repeat"] = c.repeat.val,
                    ["keys"] = new JArray(c.settingsBases.Keys.Select(k => k.GetKey())),
                }));
                return (JToken)o;
            });
        }

        /// <summary>POST /world/save {"path": "/abs/file.zip"} - blocks until the save coroutine finishes.</summary>
        public JToken Save(HttpListenerRequest request)
        {
            var body = ReadBody(request);
            var path = RequireString(body, "path");
            if (!Path.IsPathRooted(path) || !path.EndsWith(".zip")) throw new ApiError(400, $"Path must be absolute .zip: {path}");
            var dir = Path.GetDirectoryName(path);
            if (!Directory.Exists(dir)) throw new ApiError(404, $"Directory not found: {dir}");

            var done = new ManualResetEventSlim(false);
            OnMain(() =>
            {
                RequireSim();
                var saveSystem = SaveController.Instance.GetComponent<SaveSystem>()
                    ?? throw new ApiError(500, "SaveSystem component not found");
                UnityEngine.Events.UnityAction onDone = null;
                onDone = () => { saveSystem.onSavingDone.RemoveListener(onDone); done.Set(); };
                saveSystem.onSavingDone.AddListener(onDone);
                SaveController.Instance.SaveWorld(path);
                return true;
            });
            if (!done.Wait(SaveTimeoutMs)) throw new ApiError(504, "Timeout waiting for save to finish");
            if (!File.Exists(path)) throw new ApiError(500, $"Save reported done but file missing: {path}");
            Plugin.Logger.LogInfo($"Saved world to {path}");
            return new JObject { ["saved"] = path, ["bytes"] = new FileInfo(path).Length };
        }

        /// <summary>POST /world/load {"path": "/abs/save.zip"} - full scene reload, as the game's own autosave-reload does.</summary>
        public JToken Load(HttpListenerRequest request)
        {
            var path = RequireExistingZip(ReadBody(request));
            return OnMain(() =>
            {
                GameManager.StartGame(path);
                Plugin.Logger.LogInfo($"Loading save {path}");
                return (JToken)new JObject { ["loading"] = path };
            });
        }

        /// <summary>
        /// POST /scenario/start {"path": "/abs/scenario.zip"} - fresh start from a scenario file:
        /// apply its settings, install its templates, spawn as the scenario defines.
        /// Mirrors ScenarioSelectorPanel.SelectScenarioItem + StartSim.
        /// </summary>
        public JToken StartScenario(HttpListenerRequest request)
        {
            var path = RequireExistingZip(ReadBody(request));
            return OnMain(() =>
            {
                string name;
                using (var zip = ZipFile.Open(path, ZipArchiveMode.Read))
                {
                    var infoEntry = zip.GetEntry("scenario.info") ?? throw new ApiError(400, "Not a scenario: no scenario.info");
                    var info = SaveSystem.ReadJObjectFromArchive(infoEntry);
                    name = info["name"]?.ToString() ?? throw new ApiError(400, "scenario.info has no name");
                    var version = Utility.Version.Parse(info["version"]?.ToString() ?? throw new ApiError(400, "scenario.info has no version"));
                    SerializationHelper.DeserializeScenario(SaveSystem.GetSettingsOfSave(zip), version, checkForModifiers: true);
                    SaveSystem.CheckTemplatesOfArchive(zip);
                }
                SimulationManager.gameName = name;
                GameManager.saveToLoad = "";
                GameManager.StartGame();
                Plugin.Logger.LogInfo($"Starting scenario '{name}' from {path}");
                return (JToken)new JObject { ["starting"] = name };
            });
        }
    }
}
