# Frank House Hunt Implementation Plan

**Goal:** Frank follows noise and sightings through the existing house and damages Watcher without removing limbs.

**Architecture:** FrankHunt handles movement, sensing and timed attacks. ConveyorLevel retains the escape objective, checkpoints and sheep. FarmSheepRound replicates the hunt and the recovered sheep where present. SkeletonWorld resolves health and revive interruption.

**Tech Stack:** Unity NavMesh, NGO, existing Frank and house prefabs, NUnit.

1. Add FrankHunt and its route/strike rules. Resolve closed doors from the shared house, keep search tied to last sight, and test range and timing.
2. Replace ConveyorLevel's straight-line chase. Initialize it at the bedroom of the shared house, connect its participants and noise, and reset hunt state on checkpoint restore. Keep the validated late chase trigger.
3. Apply the two attacks through SkeletonWorld and the existing player impact receiver, and support dropping and picking up the quest sheep. Verify nonlethal health, intact arms, single application, lethal recovery and checkpoint behavior.
4. Compile in Unity, run focused tests and exercise the routes through the saved house. Attach comparable evidence in the draft PR and report gaps.
