# Ground road R1 — saved verified candidate

User approved `design/concepts/ground-road-r1/proposal.png`. This pass changes portal-to-forest ground only; accepted magical sign, palette, lighting and house remain unchanged.

Sole Unity operator: arrival_integrator. Ground source author: art_audit. Texture author: root. Independent review: independent_judge.

Current native baseline captured before integration in existing worktree `codex-franks-farm-blockout/output/ground-road-r1`: approved-view,road-detail,junction,forest-end-seam, each at1280×720 default and398×224 existing Readable renderer. No scene props or quest notice hidden; no exposure/lighting changes.

Accepted sign prefab/materials plus palette shader/PC pipeline hashes saved in `preserved-before.sha256`. Sign destination remains(-4,0,-80),mount scale.8.

`GroundRoadReview.cs` is integration-owned evidence helper. It captures matched cameras, targeted route/material validation and scripted CharacterController.Move short passage in actual Play Mode. Ground author owns PortalArrivalPass/ForestApproachPass/scoped ground helper; no full scene builder is to be called.

Pending scoped source handoff, native application, actual visual review and route checks. No ground completion claimed yet.

## First native integration

Scoped GroundRoadR1.Apply completed; scene saved. Ground shaders imported without errors.1356 sampled floor checks across main/foot routes show0issues; cliff floor/guard static probes retained. Accepted sign/palette/PCpipeline hash checks all match. Target(-4,0,-80),label andscale unchanged.

Actual after frames expose two visual issues sent to author/reviewer: ruts/dampness too weak to read against broad smooth soil; straight hard surface end at forest-to-old-house-path boundary. Wallbrick repeats removed and soil/litter blend exists, but this first pass is not final visual acceptance. No house rebuild requested.

## Final candidate after two correction cycles

- Final native images updated20:24; `ground-concept-unity-comparison.png` shows approved paintover beside actual same camera, plus road-detail before/after. Source images only resized for layout, not retouched. Existing Readable native398×224 variants accompany every view.
- Adjacent forecourt ground material/UV continuity explicitly authorized by root/user scope. Only named forecourt/retainedfloor visual mesh/materials harmonized; old local flat trail renderers suppressed, original physics and house geometry/props retained. Hard crosswise visual cutoff removed.
- Final material imports compile without shader errors. Shader uses actual SH/main shadows/additional lights; no fixed ambient floor, palette/exposure or global light changes.
- Static floor checks:1356 samples across both routes,0issues. Cliff static floor/unsupported-top checks pass. Accepted sign prefab/materials, palette shader andPC pipeline SHA256 all unchanged; target(-4,0,-80),label,scale.8 unchanged.
- Actual Play short passage:160native398×224frames over8.341681seconds; CharacterController.Move .12m path increments, maxhorizontalerror.017334m,Y.04..10,PASS. Existing mover disabled only in transient runtime evidence session. Forecourt seam crossingz=-36→-28:maxerror0,Y.065..10,PASS. Not human input, wagon driving or travel-time balancing.
- `ground-road-native224-walk.mp4`: above actual Play frames,3×nearest upscale to1194×672,24fps encoded preserving measured duration; no audio. `walk.txt` contains measured report.
- Fresh full main/foot controller checks:553samples each,maxerror0,Y.06514..10,PASS; cliffguard end(13.95,.06,-52.04) vsedge15,PASS. Copied `route-play-smoke.txt`. Existing portalpassage and gated seal checks also passed in `portal-play-smoke.txt`; no quest completion forced.
- Final source-only scopeguard compiled after last apply; no additional art changes. Sign tests not rerun because accepted sign code/assets untouched and hashes match.

Remaining visual difference from paintover: ruts are smoother,shallower and drier; fewer broken pools and rough banks than concept. Improvement and continuity are native, but this is not an exact concept match or user art acceptance. No third polish cycle undertaken.

Integration-owned file: `Assets/Game/Editor/FranksConveyor/GroundRoadReview.cs` only (capture/request/actual controller evidence). Ground source/material/mesh author ownership remains art_audit; textures root. No commit/push.

Final Unity UI observed in saved FranksConveyor Edit Mode after native Play checks; original scene view restored. No pending ground/sign/portal requests. Unity lease released to root.
