# Approved head-impact gameplay slice

User approved 2026-11-02: natural animated rise after three gameplay seconds down; approximately 2–3 seconds for rise, head-follow first-person camera with smoothing; quiet fading ringing and whole-image horizontal tears/flicker/band shifts; physical cannon fired once at own head by clicking a test button. Additional user request: ordinary throw direction defaults to 15 degrees above camera look, shared by preview and launch.

## Recovery
Replace simultaneous pose morph with existing Humanoid get-up clips and readable hand/knee/foot support. Inspect available clips before selecting face-up/face-down. Shortest source is approximately 3.1 seconds; use approximately three seconds, tune speed after inspecting frames. Preserve world pose when moving character root, maintain bone lengths, align with valid floor, avoid capsule penetration, restore original control states and ownership. Camera follows head with smoothing and continuous handoff. Three-second down timer and non-resetting hits remain unchanged. Manual debug K/R remains supported.

## Feedback
Accepted local head knockdown triggers quiet tinnitus and a short whole-image glitch envelope. Horizontal band displacement and brightness flicker fade completely. Body hits, NPC hits, remote observers and already-down hits do not trigger local feedback. Reuse existing ASCII pass, camera-local material state, zero effect at rest, no per-frame allocation or extra fullscreen target. Audio source independent of global listener volume. Cleanup on disable/despawn; time uses gameplay time. Existing OnGUI utility HUD is not modified by world postprocess; test panel remains readable.

## Cannon
DarkFantasy_Test gains visible stationary cannon and discoverable one-click 'shoot my head' test control; Esc frees cursor, click restores gameplay cursor. Uses actual Item_Stone, HeldItem.Release and collision path. Physical muzzle and low ballistic arc aimed at current local head; moving target can dodge. Obstructed shots fail clearly, no simulated impact or teleport. Bound spawned projectiles, never reclaim held stones, block repeat during flight/down/rise. Future accepted rule: automatic fire while players are in radius and visible. Automatic combat behavior is outside current single-shot prototype scope.

## Validation and acceptance
Inspect animated recovery frame sequence from first person and external view, prone/supine/side and repeated cycles. Test pose continuity, unchanged bone lengths, valid placement, controls and cursor restoration. Verify head/body collision routing and audio/visual lifecycle. Capture normal/glitched/recovered frames via common ASCII renderer. Test actual cannon shot. Verify +15-degree camera pitch offset uses common launch for trace and release. Multiplayer must not be claimed verified without two-client test.
