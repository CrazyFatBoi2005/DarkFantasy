# Zombie Jester — first 3D concept

Created in Blender 5.2.1 from the supplied `reference.png`.

- `zombie-jester.blend`: editable scene; character in `CHARACTER | Zombie Jester`, studio in `STUDIO | cameras and lights`.
- `zombie-jester.glb`: model only, 5,157 triangles; 10 embedded 64×64 pixel textures, nearest-neighbor sampling.
- `zombie-jester.fbx`: model export with embedded textures.
- `preview.png`, `front.png`, `back.png`: actual Blender renders of the model.
- `model-info.json`: geometry summary.

This is a static concept model, not a rigged or animation-ready production character. It has 217 mesh parts; these retain editability but should be consolidated and atlased for efficient use in a game. The silhouette, jester accessories and facial proportions are interpreted from the single front reference; rear geometry is an original completion.

The live Blender scene contains the final version. Existing Unity assets have not been replaced.

Construction scripts are retained for provenance. Rebuild in a fresh Blender file by running `build_zombie.py`, then `refine_zombie.py`, then `finalize_zombie.py` exactly once, in that order. `render_views.py` renders the three saved camera angles. Open the finished `.blend` for normal editing.
