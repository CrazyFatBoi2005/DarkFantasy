# Native UI verification — 2026-11-16

Unity 6000.5.10f1, DX11, actual `FranksConveyor` scene, loopback solo host and the authored starting `FarmNetworkLantern`. These are unedited Game view captures, not concept art or controlled HUD snapshots.

- [Legacy held label](before-held.png) → [actual-model HUD slot](held-item.png): the production presenter is disabled for the first capture and enabled for the second, within the same session.
- [Eligible pickup](pickup-prompt.png): the same real lantern after dropping it and placing it on the ground within reach. The production target query supplies the prompt. A temporary occlusion cube subsequently removes both target and prompt; production pickup then takes the same item.
- [Inventory before drop](inventory-before-drop.png) → [inventory after drop](inventory-after-drop.png): the real player and seven slots. The dropped item is deliberately displaced 12 metres to reproduce the stale cached-renderer case. The actor does not move; camera-to-actor distance changes from 5.294 m to 4.738 m as the pose changes, rather than following the discarded prop. This pair demonstrates drop stability, not the old-to-new decorative style comparison.
- [EditMode results](editmode-results.xml): 43 passed, 0 failed. Covers HUD, privacy, targeting, preview, window layout and camera bounds. [Summary](tests.txt).
- [Play report](play-report.txt): real model pixels, stable drop framing, eligible E prompt, occlusion, actual pickup, zero collected runtime errors. The blank `Player=` field is Unity's prefab-path lookup on a dynamically spawned clone; the launcher's NetworkConfig uses the canonical Player prefab.

The verification project was a physical copy of Assets/Packages/ProjectSettings, with identical SHA256 for all 11 changed C# files and the shared Player prefab. A separate temporary editor-only bootstrap limited import workers; it is not shipped. Voice login was disabled only for this solo review. No scene placement, camera aim or obstruction fixture is saved to authored assets.

Limits: one host, no second client; no current same-pose capture of the old ornate inventory; no narrow-screen visual check. Keep the PR draft until the required comparable inventory evidence and remaining integration checks are supplied. Historical test counts elsewhere are not acceptance evidence for this iteration.
