# Contributing to Selection Protocol

**Purpose:** Development workflow standards for consistent, traceable work.

---

## Roadmap-Driven Development

Direction lives in [ROADMAP.md](ROADMAP.md): phases, open questions, decisions with reasoning, known issues. It is versioned with the code and loaded into session context.

### The Roadmap

- **Phases** hold checklists of work items. Tick items in the same commit that completes them.
- **Open Questions** - unresolved design choices. Resolve by moving the answer to Decisions.
- **Decisions** - dated, one line of reasoning each. Never silently reverse one; add a new row.
- **Known Issues** - small defects not worth an issue.
- **Reference** - verified facts about the game, tooling and data formats.

Explanatory over prescriptive: state the problem and success criteria, not the recipe.

### When to Use Issues

Issues are for:
- **Bugs** worth tracking beyond a Known Issues line
- **Discrete units** that warrant their own record (a PR, an external contract change, something another person may pick up)

Not for: design discussion, phase planning, polish backlogs. Those belong in the roadmap.

### Scope

- Session scope = one roadmap item (or one issue)
- Scope creep → add a roadmap item, don't do it now
- Missing dependency → add it as an item ahead of the blocked one, or an Open Question

---

## Commit Standards

### Format

```
Brief description of change

[Optional 1-2 sentence context if title unclear]

[Closes #N - only if an issue exists]
```

Reference an issue `(#N)` in the title when one exists. Otherwise the title alone, plus the roadmap tick in the diff, is the trace.

### Examples

```
Add /load endpoint via SaveController.LoadWorld
```
```
Drive redDeathFill seasonally from server

Replaces the scenario's one-way settingsChangers ramps.
```
```
Fix pause routes in mod_client (#52)

Closes #52
```

### Rationale

- **Code details belong in code**
- **Reasoning belongs in the roadmap** (Decisions) or issues
- **Commits link the two**

No code snippets, line numbers or verbose implementation detail in commit messages.

### Push

Push at the end of every session. Unpushed work has been lost before (see ROADMAP Known Issues).

---

## Session Flow

1. **Start:** read ROADMAP.md - current phase, unchecked items, open questions
2. **Pick:** one item or one question
3. **Work:** implement, test manually, commit (ticking the item)
4. **Update:** new decisions, questions, known issues → ROADMAP.md
5. **Push**

---

**Process over outcomes. Build systems, not one-offs.**
