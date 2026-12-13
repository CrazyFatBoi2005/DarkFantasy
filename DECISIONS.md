# DECISIONS.md — AI notes per team member

Course rule: every member keeps their own lines here. Each entry says what you asked an AI tool, what it got wrong, how you noticed, and what you changed. Write only about your own part. Link the commit or pull request that holds the fix.

Use this format for each entry:

```
### YYYY-MM-DD — short title
- Asked: what you asked the agent (Claude Code, Codex, Cursor, ChatGPT…).
- Got wrong: what was wrong in its answer or code.
- Noticed by: test, playtest, Console error, review, measurement…
- Changed: what you fixed and why. Commit/PR: #…
```

---

## Плаксин Ставр (`CrazyFatBoi2005`; commits as `Plaxin Stavr` and `1nternetDirector`) — captain, Lead Developer — part: player controls, mechanics and core entities; also location blockouts, performance, VFX and concepts

Some commits under this account were pushed by a teammate from the same machine. Where a teammate's section claims the same commit, the commit is theirs.

### Animations, landscape and location layout
- Asked: agents (Claude Code, Codex) to animate creatures and the Watcher, shape the terrain and build locations on Frank's farm.
- Got wrong: animations, landscape and object layout often looked wrong in the game view: objects placed badly, terrain and paths that did not read well.
- Noticed by: checking the result in the Unity Scene and Game views.
- Changed: rebuilt these parts by hand in Unity: picked assets, placed objects, built fences and painted trails. Example commits: "Select fence styles and fit solid sections on slopes", "Join the existing FranksConveyor trails and fences", "Animate both pen pigs walking and rolling in the mud".

### One base class for every interactive zone and item
- Asked: agents to add new interactive zones and items.
- Got wrong: the code logic was usually clean, but in some cases the agent did not inherit the shared interaction base class and wrote a new interaction from scratch.
- Noticed by: code review of the agent's changes.
- Changed: pointed out the rule (all interactive zones and items inherit one shared class), and reworked those classes to inherit it. Related: "Separate aim volumes from physical colliders and fix farm interactions", "docs: define interaction targeting and item release contract".

### Natural object grips — Grip Workshop
- Asked: agents to make the Watcher hold each item naturally.
- Got wrong: the agent could not work out a natural grip on its own; poses were wrong for many items.
- Noticed by: looking at the held items in Play Mode.
- Changed: asked the agent to build a lab scene instead (`Assets/Game/Scenes/Tests/GripWorkshop.unity`) where grips are tuned by hand per item, then tuned most of the grips myself in that lab.

### Project lead
- Wrote the tasks for the team, reviewed and merged some teammates' pull requests.
- _TODO: add one concrete example with a date and PR number._

## Миша (`nikitinMaclay` / Mike) — part: _TODO_

_Add your entries here._

## Зак (`Whatever28`) — part: _TODO_

_Add your entries here._

## Артём (`Artyom`) — part: Frank's farm environment and online room list (PR #148–#154)

_Add your entries here._

## 1nternetDirector — part: _TODO_

_Add your entries here._
