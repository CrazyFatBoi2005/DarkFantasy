# Light source fitting — 2026-11-04

Three generated props are placed beside player spawn in DarkFantasy_Test under LightSource_Fitting. They use HeldItem / ItemHands: E picks up or places, holding E charges a throw. Grip transforms are authored for the current test-player carry pose and remain editable in each prefab.

- Candle: side handle, 0.22 m height, dim warm preview light.
- Ring lantern: upper ring, 0.34 m height. RingHandle is separate from LampBody. Visual/BodySuspension sits at the connector; body and Light_Preview are children of this pivot.
- Torch: wooden shaft grip, 0.46 m height, brighter short-range preview light.

LanternBodySwing drives a damped two-axis visual suspension from hand acceleration and gravity while held; it settles to the authored pose after release. This is a lightweight secondary-motion simulation, without a second Rigidbody or collision-aware hinge. Frequency, damping, maximum angle, acceleration response and smoothing are Inspector parameters. Root Rigidbody remains responsible for drops/throws.

HeldItemPresentation only draws the caption. Hands and items are rendered directly from the real character hierarchy; no first-person geometry copies remain.

The user explicitly assigned visible 2D fire to another agent. Flame anchors/effects should follow the lantern BodySuspension/LampBody, not RingHandle. This change does not implement fire, candle extinguishing or torch lifetime; accepted rules remain candle extinguishes on dropping, lantern stays lit, torch burns out over a duration still to be chosen.

Initial fitting was validated on November 4. The current physical-carry implementation below supersedes those early owner-preview renders and suspension tuning. Current suspension defaults: 1.5Hz, damping .6, maximum18deg, acceleration response .5.

## Physical carry replaces the view imitation — 2026-11-05

The user rejected the owner-only item copy and artificial forearm. That approach is removed: HeldItemPresentation now only draws a caption, HeldItemHandView is deleted, and there are no item/hand geometry copies, owner-only rescaling, or camera-specific item visibility overrides.

ItemCarryPose stabilizes the actual clavicle, upper arm, forearm and wrist before throw/grasp layers. An analytic two-bone solve keeps actual bone lengths and the item's existing attachment to ItemSocket_R. All cameras render the same physical skin, object, suspension, flame and light. Carry target, shoulder protraction, blending and response are Inspector parameters. Item Carry Rotation defines the model's intended physical orientation. Two-handed items retain their existing physical TwoHandCarry solver; throw motion takes priority over idle carry stabilization.

Light-source Grip rotations are now authored from the actual character's palm/finger basis: palm down on the ring, inward on upright candle/torch handles. The lantern grip contacts the top of the ring at local y=.33. Explicit thin-handle contact metadata avoids stopping all fingers against the bounding volume of the complete lamp.

The current character's arms are short and the eye boom is long (0.7 head-size units). Genuine hand/item visibility is consequently low in the first-person view and requires looking down. The comparison video uses the existing camera at a 75-degree downward gaze; camera FOV/position, body proportions, item scale and bone lengths were not altered for the footage. Changing the camera/body proportions for a more central view is a separate design decision.

Validation uses a real humanoid wrist-roll regression, no-stretch/grip tests, heavy carry and throw/grasp tests. Synchronized capture renders the real Player camera and a side camera in each recorded frame. The side capture restores head visibility for that camera; no hand or item transforms change between the views. Metrics and the reproducible capture snippet are in output/physical-carry/.

Current focused validation: 17/17 EditMode tests passed, including real humanoid wrist-roll stabilization, exact grip attachment, fixed bone lengths, throw/grasp and heavy two-hand carry.

## Lamp palm contact and finger curl correction — 2026-11-05

User requested fixing the lamp's crooked grasp before deciding on future first-person presentation. No arm-length/body-proportion changes are acceptable. User now considers an owner item display with a translucent hand a valid future option; this is deferred, not implemented by the grasp correction.

Two verified causes were corrected. Finger axes are cached once per unbent finger: recalculating the distal joint axis after the middle joint passed the palm normal reversed its curl. The regression's extended-tip alignment was +.149 before the fix; the closed tip must now point back toward the palm (<-.5). The legacy socket was at hand-local y=-.03 while proximal finger joints are at y≈+.11, putting the handle behind the wrist. The lantern now opts into an anatomical PalmGripSocket_R, computed at65% of proximal-joint palm length plus12mm toward the palm surface (approximately local[0,.07,-.01] on GloomSprout). The legacy socket remains unchanged for other props. Palm-contact settings belong to HeldItem and are Inspector-editable.

Lantern Grip contact moved to local y=.345 at the top of the ring. Scale remains1 and actual bone lengths are preserved. 18 focused checks passed, including palm contact, distal curl, repeated grasp/release, carry, suspension, throws and two-hand compatibility. Live lamp contact error was5.96e-8m. Close-up output/lantern-grip-fix/front.png includes a temporary neutral camera fill for reading the actual skin/contact; side.png is the unfilled view. StealthLab was restored after validation.

### Carry deformation correction (2026-11-05)
Raw unstyled review revealed that stable lamp coordinates did not guarantee valid anatomy: gait twist survived positional IK and collapsed the forearm, while narrow-handle curl overfolded fingers. Carry now starts from mesh bind rotations, shares axial wrist rotation with forearm and uses shallower narrow-handle finger limits. Body proportions unchanged. Verified20 focused tests and raw Play Mode walking/turning snapshots in `output/grip-anatomy/walking-0.png` and `walking-1.png`. Detailed finger-ring contact is still coarse; these checks are not a claim of finished bespoke grip animation.

Narrow-handle grip tuning follow-up: increased closure to54/70/34 degrees (base/middle/tip), thumb48/34/20. Compared six stronger distributions in three raw camera views;60/75/40 with thumb55/40/25 visibly reintroduced pointed folds and was rejected. Selected setting retains a margin below those visible failures; this is a visually chosen limit for the current mesh, not a general mesh-collision guarantee. Eight focused grasp/carry/throw tests passed (a3bcc0cd2e5c4d67a5c74b09859c96a5). Final static views: output/grip-anatomy/closed-final-0.png through -2.png. No new runtime walk capture for this numerical tuning.

User correction: lantern thumb belongs below the grip, not over the fingers. Palm-contact items now aim thumb closure toward the underside of the palm (depth relative to palm length), with80/24/10-degree thumb bend. Other handle grips retain previous tuning. Raw front/side verification: output/grip-anatomy/thumb-final-0.png and thumb-final-1.png. Grasp regression now checks that the thumb moves toward the palm underside, rather than merely checking finger closure.

Accepted-grip review and runtime walk/crawl check: initial carry position put lantern under the chin during crawling. Added Inspector crawlWristOffset(.8,.25,.45) in arm lengths, blended using actual ProceduralRig.CrawlWeight before existing position smoothing. This preserves limb lengths and uses the free left hand for crawl support. Re-recorded12s/288 frames walking, turning, full crawl and standing: output/grip-walk-crawl-final/comparison.mp4 (left full body, right external hand closeup, both unstyled with neutral capture lighting). Max grip displacement2.49e-6m, length error9.84e-7m, item tilt0deg; max crawl weight1. Eight grasp/carry/throw tests passed joba816982de313413cb80c46491047a373. This is not first-person footage or an exhaustive hand/head collision test; lantern remains close beside the large head. No performance claims or mesh changes. StealthLab restored after capture.
