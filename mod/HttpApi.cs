using System;
using System.Net;
using System.Threading;

namespace SelectionProtocol
{
    /// <summary>
    /// HTTP infrastructure layer. Manages listener lifecycle and routes requests to handlers.
    /// </summary>
    public class HttpApi
    {
        private readonly HttpListener _listener;
        private readonly int _port;
        private readonly ApiHandlers _handlers;
        private readonly WorldApi _world;
        private Thread _listenerThread;
        private volatile bool _running;

        public HttpApi(int port, ApiHandlers handlers, WorldApi world)
        {
            _port = port;
            _handlers = handlers;
            _world = world;
            _listener = new HttpListener();
            _listener.Prefixes.Add($"http://localhost:{port}/");
        }

        public void Start()
        {
            if (_running) return;

            _running = true;
            _listener.Start();
            _listenerThread = new Thread(ListenLoop)
            {
                IsBackground = true,
                Name = "SelectionProtocol HTTP Listener"
            };
            _listenerThread.Start();

            Plugin.Logger.LogInfo($"HTTP API listening on port {_port}");
        }

        public void Stop()
        {
            if (!_running) return;

            _running = false;
            _listener.Stop();
            _listener.Close();

            Plugin.Logger.LogInfo("HTTP API stopped");
        }

        private void ListenLoop()
        {
            while (_running)
            {
                try
                {
                    var context = _listener.GetContext();
                    ThreadPool.QueueUserWorkItem(_ => HandleRequest(context));
                }
                catch (HttpListenerException)
                {
                    // Listener was stopped, exit gracefully
                    break;
                }
                catch (Exception ex)
                {
                    Plugin.Logger.LogError($"HTTP listener error: {ex.Message}");
                }
            }
        }

        private void HandleRequest(HttpListenerContext context)
        {
            try
            {
                var request = context.Request;
                var response = context.Response;

                Plugin.Logger.LogInfo($"{request.HttpMethod} {request.Url.PathAndQuery}");

                // Route to appropriate handler
                if (request.HttpMethod == "GET" && request.Url.AbsolutePath == "/health")
                {
                    _handlers.HandleHealth(response);
                }
                else if (request.HttpMethod == "GET" && request.Url.AbsolutePath == "/game/pause")
                {
                    _handlers.HandleGetPause(response);
                }
                else if (request.HttpMethod == "POST" && request.Url.AbsolutePath == "/game/pause")
                {
                    _handlers.HandlePostPause(response);
                }
                else if (request.HttpMethod == "POST" && request.Url.AbsolutePath == "/target/info")
                {
                    _handlers.HandleGetTargetInfo(response);
                }
                else if (request.HttpMethod == "POST" && request.Url.AbsolutePath == "/target/kill")
                {
                    _handlers.HandleKillTarget(response);
                }
                else if (request.HttpMethod == "POST" && request.Url.AbsolutePath == "/target/lay")
                {
                    _handlers.HandleLayTarget(request, response);
                }
                else if (request.HttpMethod == "POST" && request.Url.AbsolutePath == "/world/zoom")
                {
                    _handlers.HandleZoom(request, response);
                }
                else if (request.HttpMethod == "POST" && request.Url.AbsolutePath == "/world/info_panel")
                {
                    _handlers.HandleInfoPanel(request, response);
                }
                else if (TryRouteWorld(request, response))
                {
                }
                else
                {
                    _handlers.Handle404(response);
                }
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogError($"Request handling error: {ex.Message}");
            }
        }

        private bool TryRouteWorld(HttpListenerRequest request, HttpListenerResponse response)
        {
            Func<HttpListenerRequest, Newtonsoft.Json.Linq.JToken> handler;
            switch (request.HttpMethod + " " + request.Url.AbsolutePath)
            {
                case "GET /world/state": handler = _world.GetState; break;
                case "GET /settings": handler = _world.GetSettings; break;
                case "POST /settings": handler = _world.SetSetting; break;
                case "POST /settings/changers/clear": handler = _world.ClearChangers; break;
                case "POST /world/save": handler = _world.Save; break;
                case "POST /world/load": handler = _world.Load; break;
                case "POST /scenario/start": handler = _world.StartScenario; break;
                default: return false;
            }
            WorldApi.Respond(response, () => handler(request));
            return true;
        }
    }
}
