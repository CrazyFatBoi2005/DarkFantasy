# Watcher Motion Lab

Open DarkFantasy in Unity, stop Play Mode, then run:

    python3 tools/watcher-motion-lab/server.py

Open http://127.0.0.1:8766 and click «Подключить предпросмотр». The current server is local-only. Unity's menu Dark Fantasy → Watcher → Open Motion Lab opens the same isolated preview.

The page displays real frames from Unity (up to 15 fps), with the Watcher model and the same WatcherStyleMotionSource used in gameplay. This is not a browser imitation. Studio lighting deliberately replaces the game darkness. The preview is empty-handed, on flat ground; gameplay keeps the existing fallback for items/crawl/physics.

The sliders alter a draft. «Сохранить для игры» writes Assets/Game/Art/Watcher/WatcherGait.asset. This asset is assigned to Player's WatcherUhpaLocomotion in ReadablePixelLab. The play-speed menu only slows the preview; speed is a preview input, not a balance setting saved to the character. Export/import transfers JSON profiles. Closing/reloading the page retains its local draft.

Implementation:
- WatcherGaitProfile sanitizes authoring parameters and maps them to UHPA.
- WatcherStyleMotionSource adds asymmetric arm gestures and shoulder attitude to UHPA pose input.
- UHPAGaitMotionSource.SetSettings preserves phase and foot contacts while tuning.
- WatcherFloatingSkull.EvaluateMotion shares the spring between gameplay and preview.
- WatcherMotionLab owns an isolated Editor preview scene, graph and native buffers; closes on Play Mode/reload.
- server.py only reads fixed preview files and writes bounded control JSON in Library/WatcherMotionLab. Save requests have a separate mailbox, so a slider update cannot overwrite them.

The editor must remain open. «Закрыть студию» releases the preview resources. Tests: WatcherGaitStyleTests, WatcherUhpaLocomotionTests, WatcherPlayerTests.
