# Gloom Sprout native motion library

Imported from the user's Meshy_AI_Gloom_Sprout_biped export. All 15 FBX files retain their original bytes, native mesh, bindposes and weights. The common visual has 1544 triangles and 52 weighted bones; the hierarchy retains the additional intermediary/end bones and finger chains.

GloomSproutMotionSetup.ConfigureImports() explicitly configures each asset as Humanoid using its own actual SmartRigArmature hierarchy, maps all30 finger joints, and keeps read/write mesh data, bones and transforms exposed. No startup auto-import. LoadClip(name) loads one animation by the short file name. BaseModelPath is Walking.fbx. Materials, cameras and lights are not imported.

Only Walking, Running, run_fast_10_inplace and run_fast_8_inplace loop. Stand_Up2/Stand_Up4 and all actions are nonlooping. Walking/Running and get-up use belongs to root integration; spells, pitch and emotes are library assets, not automatically wired to gameplay.

Imported source durations in seconds at30fps: Walking1.033333; Running0.633333; Stand_Up2 3.066667; Stand_Up4 1.666667; Angry_Ground_Stomp1.366667; Wave_for_Help_2 1.5; Zombie_Scream2.8; baseball_pitching3.966667; mage_soell_cast_1 3.5; mage_soell_cast_2 3; mage_soell_cast_4 2.2; mage_soell_cast_5 11.366667; mage_soell_cast_8 1.333333; run_fast_10_inplace0.8; run_fast_8_inplace0.7.

Validated in isolated Unity6000.5.10f1 batch import: all15 have valid humanoid avatars, positive-length human motion clips, expected loop flags, unchanged1544-triangle meshes and both IndexDistal/MiddleIntermediate finger mappings. Full mapping is52 humanoid entries. Runtime gameplay, multiplayer and visual motion acceptance were not run.
