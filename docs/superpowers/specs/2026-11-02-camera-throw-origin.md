# Camera-relative throw origin

Explicitly approved by the user: preview and actual projectile launch share a visible point just below/right of the active player camera; maximum base speed is 12 m/s. Preserve the normalised sine cycle, strength multiplier, E tap placement and current common ASCII renderer.

Default local offset is (right 0.18 m, down 0.12 m, forward 0.45 m), with forward distance increased if needed to keep the enclosing item sphere beyond the near plane. Use the active local camera's rendered eye/basis and centre viewport ray. The current held orientation is retained. Only throws relocate the item; placement still uses the hand position.

Before showing or releasing a throw, verify a sphere of the item's conservative radius fits at the eye, sweep toward the desired origin and shorten the offset before the first obstacle, then verify the final origin. Ignore the owner's hierarchy, the held item, triggers and non-colliding layers. Use bounded reused query buffers. Saturated or initially blocked queries refuse the throw and keep the item held; preview is hidden while no safe launch point exists. Never place the item beyond a wall. Forecast and release independently revalidate the same origin rule, so release remains safe when the camera or an obstacle moves after the last preview update.

Release moves the actual centre of mass to the chosen origin, commits the Rigidbody pose, enables the restored colliders and applies exactly the predicted velocity. Keep the recent parked-collider and stale-pose fixes. Shared physics description and trajectory integration remain unchanged.

Validation includes shared preview/release origin at different pitches, unchanged placement, strength/12 m/s scaling, shortened/blocked camera origins near walls, initial overlap refusal, existing throw regressions, and real physics landing above the floor. Verify common ASCII rendering remains intact. Existing user modifications to PortalFloor and game-design documents must be preserved.
