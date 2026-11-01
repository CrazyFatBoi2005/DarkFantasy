# Item selection hand cursor

Show a small ivory open-hand icon at the centre of the local player's camera when a nearby item can be picked up with E. Hide it when no eligible item is targeted, the hand is occupied, a pickup is in progress, the component is disabled, or cursor lock is released for menus. No always-visible crosshair, labels, item outline, or new controls.

Use ItemHands as the single source of target selection. The icon must represent the same reachable HeldItem that TryTake would pick up, including socket availability, one-hand support, held state, and reach. Preserve existing pickup, place, throw, and animation timing. Refresh target feedback every frame and re-evaluate on interaction. Do not show targets through solid obstacles; ignore the player's own colliders.

Render the icon as a lightweight overlay owned by ItemHands, so existing scenes and future players need no manual scene or prefab changes. Use a procedural transparent hand texture, generated once and released with its owner. Scale it for screen resolution and ensure only the enabled local camera displays feedback.

Validate compilation and focused checks for free-hand eligibility, reach, occlusion, multi-collider items, unsupported two-handed items, cursor visibility and owner lifecycle. Review the visible icon in the running Unity project if the editor is available. No networking or knowledge-system changes.
