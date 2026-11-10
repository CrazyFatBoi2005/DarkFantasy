# Ground road r1 review

Approved concept design/concepts/ground-road-r1/proposal.png. Root and independent_judge reviewed actual Unity frames after two correction cycles. Current output W/output/ground-road-r1, where W=/Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-franks-farm-blockout.

Replaced flat road/Perlin-only ground and wallbrick slab repetition with generated soil/litter albedos, coherent worldUV, curve-coordinate ruts/damp masks, irregular landing fragments. Actual lighting respected; no ambientfloor, warmadditional lights supported. Forecourt-ground harmonization removes abrupt straight boundary while housegeometry/props and collisions retained.

First two confirmed issues were nearly invisible ruts and forecourt cutoff; both improved by corrections. Actual final frames show continuousground, curved twintracks. Remaining fidelity gap: much smoother/drier/shallower than approved concept, fewer prominent wet/deep pockets and coarse ground features. No artistic acceptance claimed; show exact comparison.

Integrator confirms1356 staticprobes0issues, actual short Playwalk160frames/8.342s maxhorizontalerror.01734m, seamcrossing0error; fullmain/foot553sampleseach0error,cliffguardPASS. Root inspected walkframes0000/0080/0159 and finalcomparison/forecourtview; no visible holes/materialbreak. ShadererrorsFalse;accepted sign/palette/pipeline hashesunchanged. Video actualCharacterController scriptedmovement, native398x224 nearest3x, noaudio; not wagonplaytest or fullbuild/GPUbenchmark.
