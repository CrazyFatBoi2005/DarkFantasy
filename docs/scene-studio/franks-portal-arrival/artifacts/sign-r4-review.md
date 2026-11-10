# Sign r4 independent review — root, 2026-11-08

Approved input: main design/concepts/magical-sign-r4/proposal-r4.png. Production W=/Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-franks-farm-blockout. Root did not author implementation this pass.

## Evidence inspected
Actual Unity after-front/oblique/edge.png after both correction cycles, concept-unity-before-after.png, and actual Play frames0000/0048/0095 in W/output/magical-sign-r4/. Screenshot composition resizes/layouts actual frames, no generative repaint.

## Corrections and result
First pass: duplicate mirrored back label, smooth thick neon contour, narrow Roman smallcaps did not match concept. Fixed with outward hemisphere shader clipping in color/depth, spatial broken contour, broad Gothic lowercase and scythe F meshes.
Second pass: improved bright filament highlights, less cloud in front of lettering,64 depth samples with jitter/filtering; corrected label drift amplitude. Actual volume is visible through camera orbit; letter meshes have true sidewalls rather than duplicated flat TMP. Reusable labels and navigation retained. Foreground occlusion evidenced by integrator depth test captures; main camera runtime depth=True.

## Remaining fidelity limitations
Not a1:1 art match: glyphs more angular and less ornamented, dark edge/bevel weaker than concept; magic is broad smoky folds rather than fine clear luminous strands. Extreme edge retains some sampling texture. These remain user-facing caveats after maximum two art correction cycles, not an artistic PASS.

## Validation boundaries
Integrator reported36/36 relevant tests before final source changes; final rerun pending. Actual Play orbit96frames over5.550s, measured glyph movement.01154m, Unity Update/_Time, scripted camera orbit. Video encoding preserves measured duration via frame duplication. Root inspected representative frames, not a performance benchmark. No new audio. Fixed camera clip requested to expose subtle letter movement. No full build/network/performance acceptance claimed.

Final integrator rerun36/36 passed. Additional actual Play fixed clip96frames over5.686s, measured glyph drift.01191m; root inspected first/last frames. Saved as sign-r4-runtime-fixed.mp4. No artistic acceptance claimed.
