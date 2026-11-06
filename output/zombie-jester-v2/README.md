# Zombie Jester — volume revision v2

Modelled in Blender from `approved-turnaround.png`.

Changes from v1:
- Deep rounded cranium, shaped jaw, carved smile, inset spherical eyes and thick ears.
- Continuous three-dimensional cap with a fitted rear hem and branching drooping horns.
- Fuller chest/belly, closed elbow transitions, palms and separate fingers.
- Forward-projecting boot toe boxes and curled tips; neutral relaxed A-pose.
- Consolidated 217 mesh parts into 19 anatomical/accessory objects with one 256×256 pixel texture atlas.

Deliverables:
- `zombie-jester-v2-editable.blend` — active editable Blender session with V2 and the preserved previous scenes.
- `zombie-jester-v2.blend` — isolated generated source.
- `zombie-jester-v2.glb` — 8,903 triangles, 19 meshes, one embedded atlas/material, approximately 1.339m tall including the cap.
- `zombie-jester-v2.fbx` — model export with the texture embedded.
- `preview.png`, `front.png`, `three-quarter.png`, `right.png`, `back.png`, `rear-three-quarter.png`, `left.png` — real renders of this model, not AI images.
- `viewer.html` — interactive rotation and comparison with the approved concept. Uses the pinned Google model-viewer 4.1.0 browser module from unpkg.
- `build_zombie_v2.py` — self-contained reproducible Blender construction and rendering script. Run in a fresh background Blender process.
- `export-verification.json` — verified GLB structure, mesh/material/texture counts and texture sampling mode.

The model is static and not yet rigged or skinned. Anatomical groups help subsequent rigging, but deformation and animation still need their own pass. It is a three-dimensional interpretation of the concept, not an exact image-to-mesh reconstruction.

The previous live Blender session, including its unsaved state, was preserved as `pre-update-session.blend`. V1 files remain available in the sibling `zombie-jester-v1` directory.

To restart the local viewer, run `python3 -m http.server 8766 --bind 127.0.0.1` in this folder and open `http://127.0.0.1:8766/viewer.html`.

## Crown clearance correction

Raised the central cloth seam and inner horn vertices above the skull. `check_crown.py` verifies radial clearance through 288 upper-crown directions; all pass, with a minimum sampled gap of 15.56mm. `top.png` and `top-oblique.png` are the additional verification renders. Previous assets are retained in `before-crown-fix/`. The live editable model, GLB and FBX have all been updated.

## Recessed eyes correction

Carved actual sockets into the skull and moved the eyeballs and pupils deeper into the face. Preserved eye-size asymmetry and checked front, three-quarter and profile renders. Updated editable Blender, GLB and FBX; previous assets are retained in `before-eye-fix/`.

## Fitted eyelids correction

Added upper and lower skin eyelids that overlap the recessed eyeballs, cover the socket walls, and taper into the face. The upper lid overlaps more than the lower one. Projected the original facial UVs onto the lids for a continuous skin texture; removed the dark socket-wall material. Verified front, three-quarter and profile renders. Updated editable Blender, GLB and FBX. Previous assets are in `before-eyelid-fix/`.

## Eyelid shape replacement

Replaced the round bowl sockets and broad annular eyelid surfaces with almond-shaped facial openings, shallow curved sclera and separate narrow upper/lower eyelid lips. Eye corners taper directly into the face. The upper lid is fuller than the lower one; facial UV projection is preserved. Blender, GLB and FBX are updated; the previous geometry is retained in `before-eyelid-shape-fix/`.
