# Revival VFX / hold UI verification

15 November 2026. Implemented and validated in `main`; changes are uncommitted.

- [editmode-tests.xml](editmode-tests.xml): native Unity EditMode **31/31**, zero skipped/failed. HoldAction 12, SkeletonAssembly 6, FranksConveyor 10, FarmPartyCheckpoint 3.
- [lab-result.txt](lab-result.txt), [farm-result.txt](farm-result.txt): fresh native Play Mode PASS after the final outward arm pose. Ready/blocked previews, tap, midway cancel/ash, retained skull/health, progress, free look, docking, half-health transfer, lowering, second hold, instant action and target loss passed. The farm helper's grounded standing pose is also asserted.
- [Four videos](../../docs/team/tasks/nxvermind/media/revival-vfx-and-hold-ui/README.md): real native cameras/Canvas. Both lab clips are 11.97 s; both farm clips are 12.53 s. [media-verification.json](media-verification.json) records hashes, frame counts and successful complete decoding.
- [Startup diagnosis](startup-diagnostics.md): cold import, compilation, RAM/disk pressure and known limits. An isolated earlier worker wait was not conclusively attributed to a graphics API mismatch.

## Reproduction

Use this checkout with its editor stopped. `run-final-native-review.ps1` runs the four targeted EditMode fixtures, then `RevivalTaskReview.RunLab` and `RunFarm` in separate native Unity processes with graphics. Do not add `-quit`: the probes exit themselves. Run `encode-review.py` and `verify-review.py` with the bundled Python after the probes finish.

The encoder is the pinned FFmpeg 7.1 binary extracted from the SHA-verified imageio-ffmpeg 0.6.0 wheel in the ignored `tools/` directory. No Unity package or global Python installation was changed.

The farm uses its actual prefab in a temporary test zone. Scene and prefab files are not saved; rollback copies remain outside Assets. Physical devices are disabled only inside the probe's Unity process and restored on finish. UHPA temporarily detaches the Humanoid Avatar, so the standing check reads the authored generic bone hierarchy.

Raw frames, old failed diagnostic attempts, rollback copies, downloaded tools and preliminary managed/compiler checks remain local and ignored. The unused PID request bridge was moved out of Assets. Seven native import side effects in fonts/material/settings were backed up and restored to HEAD. Two unrelated task-card edits were preserved. No task-owned editor or watcher remains active.

This is an automated native Play Mode review, not a manual multiplayer playtest or the entire project test suite. Existing Unity Search/AI-service log errors remain outside this feature; a globally clean Console is not claimed.
