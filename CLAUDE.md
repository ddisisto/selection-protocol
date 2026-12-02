# CLAUDE.md - Project Methodology

**Purpose:** Fast context load + repeatable patterns for working on this codebase.

---

## Quick Orientation

**What is this?**
Twitch streaming experiment on [The Bibites](https://thebibites.com). Originally: chat votes K/L/X (Kill/Lay/Extend) on organisms, first L voter names the lineage. Now moving toward a perpetual, watchable-on-auto simulation (seasonal Red Death, twin worlds) with a species tree as control surface and chat as perturbation - see ROADMAP.

**Current State:**
@README.md

**Direction, phases, decisions:**
@ROADMAP.md

---

## Roadmap-Driven Workflow

**Work starts from a ROADMAP item. Issues are for bugs and discrete units only.**

See @CONTRIBUTING.md for full workflow standards.

**Quick reference:**
- Point at one roadmap item (or issue) to start a session; that is the session scope
- Tick the item in the commit that completes it
- New decisions, open questions, known issues → ROADMAP.md
- Commits: brief title, optional context; `(#N)` / `Closes #N` only when an issue exists
- Push at session end

---

## Core Values

**Fail-Fast Philosophy:**
- Strict validation, clear error messages
- No fallbacks to hardcoded values
- Example: Window auto-discovery fails if count != 1 (not found OR duplicates)
- Better to crash with explanation than silently do wrong thing

**Clean Code:**
- DRY - eliminate duplication aggressively
- Single source of truth
- Extract patterns (action registry, design tokens, etc.)
- Refactor when you see duplication

**Professional Objectivity:**
- Concise communication, no superlatives
- Technical accuracy over validation
- No unnecessary praise or emojis (unless explicitly requested)
- Focus on facts and problem-solving

---

## Work Patterns That Succeed

**1. Use TodoWrite Proactively**
- Create todos at start of complex tasks
- Mark in_progress when starting
- Complete immediately when done (don't batch)
- Exactly ONE todo in_progress at a time
- Helps track progress, shows user what's happening

**2. Parallel Tool Use**
- When tools are independent, call them in same message
- Example: Read multiple files, run multiple bash commands
- Maximize efficiency, minimize round-trips

**3. Commit Messages (Minimal & Traceable)**
```
Brief description of change

[Optional 1-2 sentence context if title unclear]
```

**Rationale:** Code details belong in code, reasoning in ROADMAP.md (or issues), commits link the two.

See @CONTRIBUTING.md for full commit standards and examples.

**4. Testing Approach**
- Write code first
- Test manually (user tests while server hot-reloads)
- Iterate based on feedback
- No premature abstraction - wait for patterns to emerge

**5. Agent-Driven Workflow (Optional)**
- For complex, well-scoped work with deep alignment established
- See [docs/AGENT_WORKFLOW.md](docs/AGENT_WORKFLOW.md) for full pattern
- Main session coordinates, agents execute implementation
- Use when: 3+ files, clear scope, context budget >60%
- Don't use when: trivial task, fuzzy exploration, item still an Open Question

---

## User Communication Patterns

**Effective:**
- "I notice X, suspect Y, here's my proposed fix Z"
- "This broke because [root cause], fix is [solution]"
- "Three options: A (simple), B (robust), C (complex). Recommend B because..."

**Ineffective:**
- "Great job!", "Perfect!", excessive enthusiasm
- Long explanations without code/examples
- Vague status updates without specifics

---

## System Architecture

**Python Layer:**
- **Flask Server** ([src/server.py](src/server.py)) - Main entry, routes, background timer
- **Vote Manager** ([src/vote_manager.py](src/vote_manager.py)) - Vote tracking, timer logic, execution
- **Mod Client** ([src/mod_client.py](src/mod_client.py)) - HTTP client for BepInEx mod API
- **Game State** ([src/game_state.py](src/game_state.py)) - Command cooldowns, context managers
- **Twitch Bot** ([src/twitch_bot.py](src/twitch_bot.py)) - EventSub integration, OAuth flow
- **WebSocket** ([src/websocket.py](src/websocket.py)) - SocketIO event handlers
- **Actions** ([src/actions.py](src/actions.py)) - Action registry (DRY)

**C# Layer (BepInEx Mod):**
- **GameController.cs** - Unity API interface (kill, lay, zoom, panels)
- **ApiHandlers.cs** - HTTP request handlers
- **HttpApi.cs** - HTTP server (localhost:5001)
- **CommandQueue** - Thread-safe command queue (background → Unity thread)

**Data Flow:**
```
Twitch Chat → EventSub Bot → SocketIO → Flask Server → Vote Manager
                                                             ↓
                                                  Broadcasts vote_update
                                                             ↓
                                            Overlay + Admin Panel (display)
                                                             ↓
                                                       Mod Client (HTTP)
                                                             ↓
                                            BepInEx Mod API (localhost:5001)
                                                             ↓
                                            The Bibites (Unity game)
```

**Design Patterns:**
- **Server-authoritative:** Zero client-side state (timers, counters)
- **Single source of truth:** Action registry, design tokens (CSS variables)
- **Fail-fast validation:** Mod API connection, vote validation, window discovery
- **DRY composition:** Templates use @includes, CSS uses custom properties
- **Threading isolation:** HTTP (background) → CommandQueue → Unity (main thread)

---

## Quick Reference

### Starting the System
```bash
# Game with BepInEx (or Steam launch options: ./run_bepinex.sh %command%)
cd ~/.local/share/Steam/steamapps/common/The\ Bibites && SteamAppId=2736860 ./run_bepinex.sh

# Mod (rebuild + deploy; .NET SDK at ~/.dotnet)
./build_mod.sh

# Terminal 1: Server (requires game + mod running)
source .venv/bin/activate
python -m src.server
# → http://localhost:5000

# Terminal 2: Bot (optional, for Twitch integration)
python -m src.twitch_bot --test  # 30s test
python -m src.twitch_bot          # daemon
```

### File Locations
- **Templates:** `src/templates/*.html`
- **Static assets:** `src/static/*.{js,css}`
- **Docs:** `docs/*.md`
- **Roadmap:** `ROADMAP.md` (direction); `gh issue list` (bugs)
- **Saves:** `~/.config/unity3d/The Bibites/The Bibites/Savefiles/`

---

## Key Learnings

**What Works:**
- Start with simplest working solution, refactor when duplication obvious
- Test manually before abstracting
- TodoWrite for complex tasks, parallel tool use for efficiency
- Minimal commit messages (reasoning in ROADMAP or issues, not commits)
- Document decisions when made (ROADMAP Decisions, not commit bodies)
- Keep the mod thin: game primitives only, logic in Python (game rewrite coming)
- Fail-fast validation > silent fallbacks

**Avoid:**
- Premature abstraction
- Hardcoded fallback values
- Client-side state (server-authoritative)
- Scope creep (add a roadmap item instead)
- Unpushed work (push every session)
- Cooldowns in admin panel
- Emojis (unless requested)

---

> "Process over outcomes. Build systems, not one-offs."
> "Democracy at any scale. 1 viewer or 1000."
> "Let them find it. Organic discovery, word of mouth."

**DEMOCRACY ONLINE**
**SELECTION PROTOCOL: OPERATIONAL**
