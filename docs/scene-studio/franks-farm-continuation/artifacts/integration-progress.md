# Studio integration — 2026-11-08

Status: integrated and checked local prototype; environment and final art remain candidates.

## Actual work
- ForestApproachPass revision1.1 applied to FranksConveyor through Unity Editor. Existing PortalArrival and Wayfinding source files preserved. One owned forest root, old scoped trail/trees disabled, scene backed up.
- Worker installed at (-23.90, -25.98, 98), selected against actual barn floor bounds. Capsule is explicitly a placeholder, not an approved character design.
- Dialogue runtime uses existing 22-node/73-choice proposed script. Shared input locks imported from main; minimal gameplay guards. Farm gate includes inactive hierarchy (confirmed regression), main was not changed.
- Branch/chat search found no existing choice runtime. User authorized implementation if absent. EventFocus sequence is a distinct existing mechanism, not reimplemented.

## Verification so far
- EditMode: 16 passed, 0 failed. XML: output/scene-studio-review/editmode-results.xml.
- Play: 19 dialogue smoke assertions passed. Actual raycast Open, offered choice, foreign lock preservation, NPC/interactor disable, phase change, external cursor unlock, NPC destroy. output/worker-dialogue/smoke-result.txt.
- Play physics: 678 floor continuity samples, 0 issues. This is not character traversal or wagon testing. output/forest-approach/validate-report.txt.
- Root observed real Game View: forest road and preserved farm beyond; existing giant quest text at portal remains visually intrusive. Do not call it approved final art.

## Limits
Local single-player farm prototype; no host/client or 2–4 readiness claim. Vegetation noncolliding. Wagon movement, chase collision design, final NPC model and UI typography not yet accepted. Preview/manual and controller route checks follow. Palette/render/lighting were not retuned in this pass; source backup assets retained.

## Measured route
Actual PlayerZombieMover walking, configured4.093m/s, no sprint/jump, one setup teleport. Portal(0,-94) to house approach(0,-12):23.293s real/23.307s game. Reverse23.946s/23.948s. Both endpoints reached, no traversal timeout. output/forest-route/walk-report.txt and five real ScreenCapture PNG. This is automated controller traversal, not a human wayfinding playtest.

## Visual review
Independent forest review: candidate only; cliff/drop not readable in supplied views, paving-to-road seam too hard, forest enclosure weak. Read forest-visual-review.md. Dialogue first preview failed framing despite logic passing; correction in progress, do not cite that capture as readable UI.

## Final UI and manual checks
Local dialogue-only shader removes foreground occlusion while retaining the same pixel-world render. Final intro and four-choice repeat nodes show the full panel. Root observed physical Down+Enter changing the reply, Escape closing, and F reopening after restoring gameplay cursor lock. Final typography and NPC appearance remain provisional; global palette/render/held item were not changed.

Final v0.5 Play smoke rerun at18:02:08:19 assertions passed. Initial16 EditMode tests passed before visual-only material/framing changes; final visual changes compiled and were exercised in Play. Failed framing/depth captures preserved separately. Latest view: output/worker-dialogue/preview.png; intro: preview-intro-final.png. Existing close foreground object outside the panel remains a separate visual issue, not silently fixed.

End state: scene saved, returning to Edit Mode; root verifies status.txt before releasing lease. No paid calls, commit, push or merge.
