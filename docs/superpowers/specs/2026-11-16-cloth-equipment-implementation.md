# Approved cloth equipment UI implementation

User explicitly selected the open-right-description overview and requested implementation plus PR publication. Canonical approved image: codex-clipboard-ca95eccb-e200-4767-96c2-6b55a32f6c9d.png; local matching proposal output/ui-concepts/2026-11-16-cloth-courtyard-v2/B-overview-open.png. Earlier stone arch / microscopic carving and right-card cloth alternative are superseded. No further design approval is required for routine implementation choices in this scope.

## Presentation

Use actual game location and actual shared Player/Watcher render, not the concept's generated courtyard/player/item pixels. Palette C and world lights/renderer settings stay unchanged. UI-only darkening may be adjusted to retain visible location depth. Still frontal player occupies about58–60% of viewport height in overview, skull around22%, feet around80%, with the source model proportions intact. Anatomical inspection smoothly zooms/pans to the selected region; Back/reopen restores overview. No live-rig writes or actor movement.

Exactly4 clothing cells in one slim cloth-backed column left of the player, and3 cells right (amulet, usable hand, blank unlabeled reserve), first3 row heights aligned. Thin quiet cell outlines/captions and subtle selection, no heavy stone rims. Small cloth title tab; no long title rule and no footer rule/ornaments. Footer retains action text. Right description stays open on a restrained transparent wash, no full cloth patch or stone/card enclosure. Internal item/stat rules remain. No invented equipment, empty-slot item art or class picker.

Cloth backing is decorative reusable transparent artwork, with sparse seams and broad painted patches at low-poly/PSX density, no baked text/items. Native importer owns sprite metadata. Item icons/portraits still use actual game meshes/materials. Keep stable readable typography and control hit areas.

## Layout and interaction

The separate compatible-item chooser is materially wider (about22–25% of a wide screen), with full-width readable item rows. Only owned compatible items appear; use a real empty state otherwise. Opening a slot moves the COMPLETE paperdoll and both equipped columns right just enough to clear the chooser. All7 cells remain visible and actionable. The retained right card updates only when inspection explicitly changes; equip/unequip/hand activation remain distinct authoritative actions. One active hand item, reserve blank when unoccupied. No new gameplay or item state model.

Use the existing1120×630 logical canvas and safe-area fit, with a pure layout rule for minimal drawer clearance, persistent actual portrait viewport and fractional fit handled consistently. Check normal wide and narrow16:9 sizes. Prefer using existing free left margin rather than blindly adding the entire chooser width. Selection target/description stay distinct from category camera focus. Dynamic row labels must fit without truncating category or item names. Keep existing WindowRouter/input ownership and all legacy hand/equipment constraints.

## Rendering and known defect

Retain isolated EquipmentCharacterPreview and existing scale/bounds/ownership fixes. Fit frozen real geometry to its actual UI rectangle. Remove redundant portrait RectMask2D (the render texture already bounds the portrait); only the item-list scroll viewport needs clipping. This is an initial targeted correction for observed intermittent UI strips, not proof of its cause. Inspect native screenshots of every focus/category and a populated candidate row; if clipping remains, diagnose and fix the confirmed render/UI interaction before reporting success. Maintain clean owned mesh/camera/light/RT disposal and unchanged source rig/gaze/camera restoration. Keep8-fps gameplay poses unchanged.

User correction during final review: zoomed torso/hand still hit the small portrait texture rectangle, producing a hard cut mid-screen. Extend the portrait raster beyond the visible screen with overscan and compensate projection by viewport height. This preserves the approved overview size and anatomical zoom, while partial body parts leave only through the screen edge. The requirement does not remove anatomical zoom or promise the whole body stays visible during a close-up. Keep title/footer readable and verify all focus states again before publication.

## Validation / publication

Fresh native compile and current console errors, focused EditMode tests, actual FranksConveyor solo host screenshots: overview held/empty, all six anatomical focuses, wide hand chooser with real candidate/description, empty head chooser, Back/reopen, drop displaced12m, source-pose immutability and near-wall case. Add layout/scroll/label tests where meaningful; no mirrored decorative tests. Validate7 cells clear of chooser/card at1920×1080 and1280×720. Inspect actual images for missing glyph/frame strips. Record measured overview occupancy, actual test results and limitations; two-client/latest-main/every-location checks are not implied.

Preserve unrelated dirty art/settings and current shared Player. Reuse current codex/equipment-ui checkout; no branch creation needed. Publish scoped source/art/spec/evidence/docs on existing draft PR56, with current limitations and no automatic merge. Update canonical design/UI docs and handoff. [Readability and feedback](../../../notes/01_геймдизайн.md#игрок-и-обучение) justify clear cell labels/selection and wider candidate rows; cloth/air/material are explicit user decisions, not mandates from reference notes.

## Publication checkpoint

The model crop correction and cloth layout are verified in1920×1080. The label-strip acceptance criterion is still unmet in some right-card frames; it is recorded explicitly in evidence and PR56 remains draft. Publication is for review, not a claim that every visual issue is closed. Latest user preference makes1920×1080 the canonical target; older720 compatibility captures are kept outside final evidence.
