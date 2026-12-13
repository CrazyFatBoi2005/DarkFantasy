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

## Плаксин Ставр (two own accounts: GitHub `CrazyFatBoi2005`, commits as `Plaxin Stavr`, and `1nternetDirector` on his Mac) — captain, Lead Developer — part: player controls, mechanics and core entities; also location blockouts, performance, VFX and concepts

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
- Example: on 2026-11-16 reviewed and merged Закир's raven model PR [#64](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/64) (PSX model cut to 998 triangles).

## Абдулжанов Закир (`Whatever28`) — part: UI and menus; also sound, concept art, 3D models, castle hub

Decisions for my areas only: **UI and menus** (owned code system), **sound design**, **concept art**, **3D models**, **castle hub location**. Each entry gives what was decided, why, and where the evidence is.

Status: **Accepted** = agreed in the team's decision log; **Implemented** = in `main`; **Open** = in a PR or branch, not merged yet. Numbers marked *hypothesis* are tuning defaults, not playtest-validated values.

Sources: `docs/game-design/decisions.md` (team log, mostly Russian), `docs/ui/*.md`, `docs/game-design/music-and-sfx.md`, PR descriptions on GitHub. The castle hub decisions are in `docs/game-design/castle-hub-proposal.md` and `castle-portal-travel.md`. These two files exist only in my local working copy, not in Git yet.


### UI and menus (my owned code system)

| # | Date | Decision | Why | Status · evidence |
|---|---|---|---|---|
| U1 | 2026-11-10 | **All windows go through one `WindowRouter` with a stack** (`UiWindowStack`, `IUiWindow`). Only the top window gets focus and Esc; closing returns focus to the window below. | Menu, equipment, quest sheet, voice settings and the desk all open windows. Without one owner, two windows reacted to the same key. | Implemented · `docs/ui/window-system.md`, PR #12 |
| U2 | 2026-11-10 | **Gameplay input is blocked through `IDisposable` leases** (`GameplayInputGate.Acquire/Dispose`), not a single `isMenuOpen` flag. Gameplay scripts only ask `Blocks(player)`. | Windows, cutscenes and the night blackout lock input independently. A shared bool lets one system unlock input another still needs. | Implemented · used by movement, hands, stealth, dialogue, farm |
| U3 | 2026-11-10 | **The closing frame is suppressed** (`SuppressCurrentFrame`, `BackConsumedThisFrame`). | The Esc or click that closes a window must not also throw an item or open the pause menu in the same frame. | Implemented · `WindowRouter.RouteBack` |
| U4 | 2026-11-10 | **Physics and network are never paused by UI**; the UI does not re-enable movement or hands that another system disabled. | It is an online co-op game, so the world keeps running for the other players. | Implemented · `docs/ui/window-system.md` |
| U5 | 2026-11-11 | **Equipment window: seven cells**: four clothing (head, torso, bracers, pants), amulet, two hand positions. Choosing a slot opens owned compatible items. The paperdoll shifts right and all slots stay visible. The last inspected card stays on the right. | One screen shows everything the player wears, without losing context while browsing. | Accepted · Implemented · PR #12 (128/128 native UI tests) |
| U6 | 2026-11-11 | **Inspecting and equipping are separate actions.** Equip/unequip are requests to the host. The UI shows *pending* until the replicated snapshot confirms, or `LastError` changes, or 5 s pass (*hypothesis*). | The host is authoritative. The UI must never show a change the host rejected, so co-op players stay in sync. | Implemented · `EquipmentWindowBinding` |
| U7 | 2026-11-10 | **Thumbnails and the portrait come from the real game meshes and materials**, never from a copy of the gameplay prefab. | Instantiating the prefab would run its `Awake`, physics and network scripts. Copying only the renderers is safe and always matches the game. | Implemented · `EquipmentItemPreviewCache`, `EquipmentCharacterPreview` |
| U8 | 2026-11-10 | **Empty slots stay empty**: no silhouettes; the empty second hand position has no label. | Placeholder art looked like owned items and confused players. | Accepted · PR #12, #56 |
| U9 | 2026-11-16 | Visual direction iterated **Gothic → "Dark Cathedral" → Cloth**. The final choice is **cloth columns** with a free centre and an open description panel on the right. | The minimal screen felt empty. The stone cathedral was too heavy. Narrow dark cloth strips keep the gothic mood and leave the character readable. | Accepted · Implemented · PR #56, `docs/ui/cloth-art.md` |
| U10 | 2026-11-16 | **Gameplay HUD uses Model–View–Presenter** (`GameplayHudPresenter` → `GameplayHudModel` struct → `GameplayHudView`). It shows the actual held item and the pickup prompt. | The view never reads gameplay objects, so it is easy to test and restyle. | Implemented · PR #56, `docs/ui/gameplay-hud.md` |
| U11 | 2026-11-21 | **English is the single interface language**; the main menu keeps a Russian toggle and English is the default for new profiles. | Mixed Russian and English controls in the HUD were confusing. | Accepted · Implemented |
| U12 | 2026-11-26 | **Every widget comes from one shared prefab library** (`Resources/UI/Library`, 223 prefabs and variants). Controllers supply data; font, size, frame and states come from the prefab. | One source for the look. Changing one prefab restyles every screen. A missing prefab throws a clear error instead of drawing a broken widget. | Implemented · PR #116 (merged by me), `docs/ui/shared-library.md` |
| U13 | 2026-11-26 | **Six shared widget states**: normal, focused, selected, disabled, success, error (`UiWidgetStates`). | Menu, dialogue, shop and equipment show focus and errors the same way. | Implemented · PR #116 |
| U14 | 2026-11-27 | **The UI visual standard comes from the already approved scenes**: Departure Mono from the menu/HUD, PT Serif for the cloth equipment, colours from the "Ashen Night" palette. A new Inter-based candidate was rejected. | Consistency with work the team had already accepted, instead of a new style per PR. | Accepted · PR #117, `docs/ui/visual-standard.md` |
| U15 | 2026-11-25 | **Key labels always show the current binding** (`ControlBindings`, `UiKeycap`). | After rebinding (for example Esc → F9), the hints must not lie. | Implemented · PR #105, #117 |
| U16 | 2026-11-01 | **Settings are stored locally in PlayerPrefs** (language, fullscreen, volumes). | There is no account system, so there is nothing to sync to. Settings belong to the machine. | Implemented · `AdaptiveMainMenu`, `GameAudioSettings` |

### Sound design

| # | Date | Decision | Why | Status · evidence |
|---|---|---|---|---|
| S1 | 2026-11-29 | **AudioMixer with Music and SFX groups feeding Master**; three independent sliders. Each slider keeps the other two saved values. | Players can mute the music and keep the gameplay-critical sounds. | Accepted · Implemented · PR #140 (44/44 native EditMode tests), `docs/game-design/music-and-sfx.md` |
| S2 | 2026-11-29 | **Linear slider value → decibels**: `20·log10(v)` with a −80 dB floor. `AudioListener` stays at 1. | Hearing is logarithmic, so a linear slider feels even. Keeping the listener at 1 avoids applying the master gain twice. | Implemented · `GameAudioSettings.LinearToDecibels` |
| S3 | 2026-11-29 | **One persistent music `AudioSource`** (`DontDestroyOnLoad`), started once. | The track does not restart or double on scene changes. | Implemented · `GameAudioRuntime` |
| S4 | 2026-11-29 | **All effect sources route to SFX** (`RouteSfx`, `PlaySfxAtPoint`). Spatial one-shots clean themselves up even when game time is stopped. Voice chat stays on its own Vivox controls. | The SFX slider covers every effect, and no audio objects leak. | Implemented · PR #140 |
| S5 | 2026-11-28 | **UI sounds from Kenney Interface (CC0)**, one cue per UI event, through one shared source, at most once per frame. | A licence-safe, consistent sound set. The per-frame limit stops stacked clicks during fast navigation. | Implemented · PR #123, `UiAudio` |
| S6 | 2026-11-29 | The current music track (`Music_Suspenseful.ogg`, source gain 0.2) is a **temporary prototype**, not the final soundtrack. | It was chosen from files already in the project, so the mixer could be tested. | Accepted as temporary · Open: choose the final soundtrack |
| S7 | 2026-11-15 | **FMOD Studio project kept as the authoring source**, with a reproducible bank build script; Unity runtime integration is deferred. | Prepares adaptive audio without risking the working Unity audio. | Implemented (project only) · PR #11 |

### Concept art

| # | Date | Decision | Why | Status · evidence |
|---|---|---|---|---|
| C1 | 2026-11-27 | **Castle hub = tall gothic hall** with a short vestibule, gallery and a window to the bridge/farm; one dark-fantasy style throughout. | The hub is the team's home between missions. It must feel like the necromancer's castle and show where the farm is. | Accepted · `castle-hub-proposal.md` (local) |
| C2 | 2026-11-28 | Iterate concepts **v02 → v13**: extra portal frames and statues removed (v03); the side door was replaced by stairs down to the lantern store and the necromancer's door (v09); the portal was centred (v10–v11); style aligned with the skeletal player (v12); reverse view with dark gates (v13). | Each version answered one review comment, so the layout could be approved before building it in Unity. | Accepted for building · `output/castle-hub/concepts/` (local) |
| C3 | 2026-11-28 | **Prop concepts before modelling**: necromancer door v2, portal guardian v3, gates, column, carpet. | Approving the look in 2D first is cheaper than remodelling. | Done · branch `codex/castle-hub-props` |
| C4 | 2026-11-16 | **UI art directions compared side by side** (Ashen Cabinet, Gothic, Dark Cathedral, Cloth) before implementation. | The team chose from real alternatives, not from one draft. | Done · `docs/ui/cathedral-art.md`, `cloth-art.md`, `equipment-art-b.md` |

### Castle hub location

| # | Date | Decision | Why | Status · evidence |
|---|---|---|---|---|
| H1 | 2026-11-28 | **One portal in the castle.** The destination follows the linear story; the portal opens only when the current quest is available, and the location is faintly visible inside it. | Players should not choose from a menu. The portal state itself tells them whether they can go. | Accepted · `castle-portal-travel.md` (local) |
| H2 | 2026-11-28 | **The whole party travels together**, and returns only after completing the goal. | Keeps the group in one scene, so co-op never splits between the hub and a mission. | Accepted · `castle-portal-travel.md` (local) |
| H3 | 2026-11-29 | **First walkable build** `CastleHub.unity` plus `CastleHubEnvironment.prefab`, reusing the shared Player, lantern, door interaction and portal VFX. | Reuse means the hub behaves exactly like the rest of the game, with no special player. | Open · PR #124, branch `codex/castle-portal-vfx`; 45/45 EditMode, Play Mode passed |
| H4 | 2026-11-29 | **Cheap set dressing**: 130 decorative lanterns combined without individual lights or rigidbodies; carpet dust from one pooled emitter, cap 128, with no per-particle networking. | Atmosphere without per-object physics or network cost. Totals: 42 mesh renderers, 14 lights, 135,097 triangles. No performance measurement is claimed. | Open · PR #124 |
| H5 | 2026-11-29 | **The farm preview inside the portal is a stored game capture**, not a second live camera. | A live second world would double the rendering cost. | Open · PR #124 |
| H6 | 2026-11-29 | **The hub is not merged into `main` yet**; the hub in `main` is `PortalFloor`. | It needs a team review before it replaces the current hub. | Open |

### 3D models

| # | Date | Decision | Why | Status · evidence |
|---|---|---|---|---|
| M1 | 2026-11-14 | **Necromancer raven, concept A**, with a collar and bone seal. | A recognisable bird with a small detail showing it belongs to the necromancer. | Accepted · PR #13 |
| M2 | 2026-11-15 | **Raven flight lab at 8 fps poses** (take-off, flight, landing between two trees). Smoothness comes from wing timing, not a higher pose rate. | The team rule is that all character animation runs at 8 fps; the root motion and game time stay smooth. | Implemented (lab) · PR #13 (13/13 EditMode, Play Mode passed) |
| M3 | 2026-11-16 | **Raven V19**: smooth head, three dark eyes, broken shackle on one leg; tattoos and the old collar removed. | A stranger, more memorable silhouette that fits the dark world. | Accepted · PR #64 |
| M4 | 2026-11-16 | **PSX budget about 1,000 triangles.** The Meshy source has 1,048 triangles; the game copy has **998**, with a 2048² albedo. | Matches the retro low-poly look and keeps the model cheap. | Done · PR #64 (31/31 manifest entries verified) |
| M5 | 2026-11-15 | **Frank, static model first, then a test walk at 8 fps** in isolated review scenes. | Approve the shape before animation work, without touching game scenes. | Done · PR #14 |


#### Open questions (mine)

- Final soundtrack and mix balance (S6). FMOD runtime integration (S7).
- Merge the castle hub (H6) and switch the game's hub from `PortalFloor`.
- Move the equipment layout from code into a prefab; add in-game key rebinding; test with a gamepad.
- Swap the raven V19 asset into the in-game hint raven.

### What AI got wrong (required by the course)

Three cases from my areas (UI, 3D models). Sources: PR descriptions #116, #117, #64; `docs/game-design/decisions.md`; `docs/ui/visual-standard.md`; `docs/ui/prefab-library-audit.md`; `output/necromancer-raven/meshy-three-eye-v19/README.md`.

#### 2026-11-27 — AI proposed a new UI style instead of the approved one (PR #117)
- **Asked:** rebuild the game screens on the shared UI library in one consistent style (the re-acceptance of PR #116).
- **AI got wrong:** it introduced its own fonts (Inter) and colours instead of reusing the look of the scenes we had already approved. It also treated "the prefabs exist and the tests pass" as proof that the style was right.
- **Noticed by:** reviewing the PR #117 screenshots next to the approved menu, HUD and equipment screens: the fonts and colours did not match.
- **Changed:** rejected the candidate and moved PR #117 back to draft. I wrote `docs/ui/visual-standard.md` with the approved sources:
  - Departure Mono and the existing palette for the menu and HUD (main text `#F1E6CC`, secondary `#BDBAA9`);
  - PT Serif for the cloth equipment;
  - the world-hint fonts for the shop title.

  The file is linked from `AGENTS.md` as mandatory context. I then aligned the shared fonts and colours (commit `4a6ae8761`). New rule: passing tests do not count as visual acceptance.

#### 2026-11-26 — AI built each screen's widgets in code with its own fonts (PR #116)
- **Asked:** move all game screens onto one shared UI library, keeping the approved menu, equipment, inspection and Atlas.
- **AI got wrong:** the earlier AI-generated screens each built their widgets directly in code, with their own fonts and colours:
  - Inter in the dialogue panels and Departure Mono in the HUD;
  - IMGUI scaffolding in the voice settings (F2) and the Atlas;
  - the approved shop prototype was never ported.

  The same kind of button or text looked different from screen to screen.
- **Noticed by:** a screen-by-screen inventory before the migration (`docs/ui/prefab-library-audit.md`). It records, for every screen, which script builds it and which font it uses.
- **Changed:** moved every widget into one shared prefab library (`Resources/UI/Library`, 223 prefabs and variants). Controllers now pass only data and state; font, size, frame and widget states come from the prefab. A missing prefab throws a clear error.

#### 2026-11-16 — Meshy model over the polygon budget (PR #64)
- **Asked:** a low-poly PSX raven generated by Meshy from the three V19 views, with a target of 1,000 triangles.
- **AI got wrong:** Meshy returned 1,048 triangles, even though the request set `target_polycount = 1000`.
- **Noticed by:** checking the real GLB with the Meshy CLI (`inspect faces --max-faces 1000`), which reported 1,048.
- **Changed:**
  - Kept the Meshy original untouched. In a separate copy in Blender, removed 50 triangles from the body and inner wings.
  - Locked 235 vertices of the head, eyes, legs and shackle so they could not move.
  - Result: **998 triangles**, same 2048² texture. The front silhouette matches the original (IoU 0.999), and the head is unchanged pixel for pixel.
  - Re-imported the FBX in Blender to confirm the count: 998.

## Останин Артём (`Artyom`) — part: Frank's farm environment and online room list (PR #148–#154)

### What AI got wrong (required by the course)

These examples cover my work on the Frank’s farm environment and online room list (PRs #148–#154). Each entry describes a specific problem I noticed and how I addressed it.

#### 2026-12 — Environment placement needed hands-on correction (PRs #148–#152)

- **Asked:** use AI assistance to refine the farm, mine descent, rest room and Straight Dock environment.
- **AI got wrong:** the AI agent often placed objects poorly. Its first-pass arrangements did not reliably fit the terrain or the intended layout, so I had to repeatedly reposition or rework props by hand. The result needed frequent human review and manual scene editing.
- **Noticed by:** inspecting the scenes in Unity and checking clearances and object placement. For example, the mine descent and turning areas were checked with Route Clearance probes.
- **Changed:** I reviewed and refined the scenes by hand: repositioned props, revised the fence and terrain transitions, rebuilt parts of the mine dressing and adjusted the dock environment. The results and checks are documented in [PR #148](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/148), [PR #149](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/149), [PR #150](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/150), [PR #151](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/151) and [PR #152](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/152).

#### 2026-12-12 — Local work was not preserved during a branch reset (PR #153)

- **Asked:** keep my reviewed farm and UI changes and prepare the remaining work for integration.
- **AI got wrong:** Codex reset the local `main` branch to `origin/main` before all of my local commits had been transferred. As a result, 18 commits remained only in a local backup branch, and another change was on a separate local branch.
- **Noticed by:** checking the branch history and comparing the changes I had already reviewed in Unity with what had reached `main` and the existing PRs.
- **Changed:** I recovered the missing commits and submitted them in [PR #153](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/153). I integrated the scene edits object by object and resolved overlaps with the already merged farm and mine changes.

#### 2026-12-12 — Automated scene captures were unusable (PR #153)

- **Asked:** capture comparable before-and-after Unity scene views for the PR.
- **AI got wrong:** the automated capture produced unusable frames and crashed the Unity Editor once.
- **Noticed by:** reviewing the generated frames and observing the Editor crash during capture.
- **Changed:** I did not attach misleading or unusable images. I documented why comparable captures were missing in [PR #153](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/153); the scene work had been visually reviewed in Unity before the local changes were lost.
