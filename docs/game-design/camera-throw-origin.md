# Camera-relative throwing — accepted November 2, 2026

The user explicitly approved a real launch point just below/right of the camera, the preview starting at exactly that point, and maximum base speed 12 m/s. This supersedes the earlier hand-space launch origin and 6 m/s default in the original throw slice.

Rationale: an offscreen carried item hid the start of the arc, making release timing and landing direction difficult to read. A visible start and matching physical release make the forecast actionable. Moving only the drawn line would misrepresent the throw, so both use the same launch description.

The launch direction is the centre viewport ray of the active local player camera. Default offset is 0.18 m right, 0.12 m down, 0.45 m forward; forward clearance expands for large props and the near plane. These offset values remain tuning hypotheses. Base maximum is 12 m/s, multiplied by hero strength and the sine cycle (minimum30%, maximum100%; updated2026-11-04). Short E presses still place the item at the hand.

A conservative sphere must fit at the camera eye. A sweep shortens the offset before nearby obstacles. Release revalidates the origin rather than trusting an old displayed forecast. If no safe point exists, keep the item held and hide the preview until there is room. The item must never be relocated beyond a wall.

The trajectory and first-impact marker remain world geometry processed by the common ASCII renderer. Reuse query/point buffers and render objects; calculate only during charging, at most 30 Hz.

Validation covers shared preview/release COM at rotated camera poses, new-player speed, wall clipping and initial blockage, obstacle appearance after a forecast, unchanged placement, parked colliders, and physical upward launch/landing. A GPU test renders from the actual camera-origin API with the carried item behind the viewer, and checks ASCII processing, physical release and wall occlusion.
