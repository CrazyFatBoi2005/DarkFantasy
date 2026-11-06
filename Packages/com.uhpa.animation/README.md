# UHPA experimental package

Universal Humanoid Procedural Animation. Version 0.1.0 is an isolated technical prototype, not a complete production locomotion system.

## Boundaries

Runtime contains semantic anatomy profiles, binding, two-segment IK, limb availability/capabilities, damage transition effects, independent physical proxies, low-pose recovery and a limited flat-ground crawl. Editor contains bind-pose analysis, geometry calibration, bounded probes and versioned profile authoring. It has no dependency on DarkFantasy, MCP, URP, ProBuilder or an online AI service.

The project-specific laboratory is outside this package, in Assets/UHPAPlayground. Existing game characters have not been migrated. AI authors profiles through editor APIs; gameplay uses saved C# data and has no runtime AI dependency.

## Integration contract

Use a separate metric scale-one actor root around the visual hierarchy. RigDefinition maps semantic roles to relative bone paths and stores calibrated local frames, reference poses, support offsets and head collision geometry. Preserve the original model, bone hierarchy, weights and importer. Read-only meshes require editor-cached head geometry instead of a tiny fallback sphere.

Only one system may own the body at a time: motor, physical bridge, or recovery. Apply damage revisions/action IDs and acknowledge hand release before using that hand as support. Physical fall must not wait indefinitely for inventory acknowledgement. Recovery/Crawl drivers change the pose, not the game motor's root movement.

Quality reports bind to the current source fingerprint, profile revision/digest and numeric quality-policy digest. Run current probes after edits. Accept creates a separate profile asset; it does not overwrite the previous version or constitute human visual approval by itself.

## Physics prototype requirements

The three-rig clinical fall matrix currently meets frozen contact tolerances with a maximum fixed step of **0.001 seconds**, CharacterJoint constraints, bounded mass/inertia ratios and calibrated collision volumes. The .0025-second configuration could pass an isolated matrix but failed repeated end-of-suite impacts. The .005 and .01-second configurations also failed the strict impact clearance criterion. This is an explicit prototype limitation, not a claim that 54 physical actors can meet the frame budget.

The package never changes Time.fixedDeltaTime. A host must supply a suitable simulation configuration and restore any global settings it owns. The separate lab uses a reversible LabPhysicsClock lease. Fixed-step accuracy and performance on a different host must be measured again; merely importing the package does not configure the project's physics clock.

## Validation and limitations

Unity 6000.5.10f1 was used. Test assemblies are gated by Unity Test Framework availability; enable this package in the host manifest testables list to run them. Independent compilation without DarkFantasy and without Test Framework is checked separately.

Normal procedural walking/running, stairs/platforms, full limb-loss coverage, networking and production inventory integration are later stages. The clinical missing-limb flag does not cut the visual mesh. Human assessment of candidate anatomy profiles, animation appearance and camera comfort remains pending.
