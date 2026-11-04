# Class texturing references — left, right, back

2026-11-02. Built-in image_gen image edits based on final front masters in ../master-v2/.

Each class folder contains front.png (unchanged approved master), left.png, right.png and back.png. Left/right are the CHARACTER'S anatomical sides, not the viewer's. Filenames and the visible eye/shoe distinguish them.

## Shared side conventions

- Anatomical right eye: larger oval eye (image-left in front).
- Anatomical left eye: smaller eye (image-right in front).
- Anatomical left foot: original plain brown shoe.
- Anatomical right foot: costume-specific added boot.
- Strongman pauldron: anatomical left shoulder.
- Mage book and Kostoprav sling: anatomical left hip.
- Rogue bonnet: short and silly, entirely above the exposed ears.

## Purpose and limits

These are generated supplemental image references for texturing/model reconstruction, not renders of one completed 3D model. Hidden side/back surfaces are conservative continuations of the front design. The front masters remain authoritative for identity and costume. Check the generated 3D mesh for consistency before applying texture projections. Preserve one shared body during actual 3D integration.

Full prompts are stored in prompts.json. The delivery archive includes all four views per class.
