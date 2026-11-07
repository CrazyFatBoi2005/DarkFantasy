---
name: character-to-3d
description: Turn an approved 2D character concept into a textured low-poly mesh inside the Unity project — orthographic model sheet, view splitting, image-to-3D generation, import, in-engine verification. Use when a creature or NPC needs to become an actual asset.
---

# Concept → mesh

Для ассетов нового 224p-рендера применять общий [стандарт концепта и модели DarkFantasy](../darkfantasy-model-style/SKILL.md). Проверка в 224 строки первична; прежняя ASCII-проверка нужна при работе над этим режимом.

Verified end to end on the zombie (2026-07-26). Cost: **30 higgsfield credits**, ~8 minutes.

**Before any paid generation, ask the user.** Every call, not once per session. Free steps — image generation through Codex, uploads, `get_cost`, `job_status` — need no confirmation; submitting a paid job does. See the `ask-before-higgsfield` memory.

## 1. Orthographic model sheet (free, gpt-image-2)

The approved concept is usually a dynamic hero pose — useless as modelling input. Generate a proper sheet instead, with the approved image attached so the character does not drift:

```powershell
$p = @'
<prompt>
'@
$p | codex exec --skip-git-repo-check -i <approved-concept.png>
```

The prompt must ask for, in this order: **front / left side / back in one row, same scale, common ground line, head tops level; relaxed A-pose; orthographic, no perspective, no foreshortening; completely flat shadowless frontal light; plain flat mid-grey background, no gradient, no floor**. Then repeat the character's fixed traits so they survive, and list the negatives (perspective, dynamic pose, bent knees, cast shadows).

**The generators refuse bare skin.** A shirtless humanoid comes back from higgsfield as `status: nsfw` with no mesh (credits are not charged). Dress the character in the sheet — a full tunic covering the torso — and it passes. Keep exposed skin to head, forearms and lower legs.

## 2. Split into separate views (free, in-editor)

Multi-image models want three separate files, not one sheet. Do not cut into equal thirds — neighbouring hands bleed into the edges. Detect content instead: sample the flat background colour at pixel 0, mark columns holding enough differing pixels, take the contiguous runs, pad by ~24 px. Implemented with `Texture2D.GetPixels` in a `Unity_RunCommand` snippet.

## 3. Generate the mesh (paid — ask first)

```
model: meshy_multi_image_to_3d
should_texture: true, enable_pbr: false
target_polycount: 1500, topology: quad
pose_mode: a-pose, symmetry_mode: off
```

`symmetry_mode: off` matters when the design is deliberately asymmetric (one shoe on, one off) — otherwise the service "fixes" it.

`target_polycount` is **advisory**: asking for 1500 returned 3128 triangles. Run `meshy_v5_remesh` afterwards if the budget is hard.

`enable_pbr: false` because the ASCII pass never samples roughness or metallic (see `concept-art`).

Flow: `media_upload` → PUT the bytes with `curl.exe` → `media_confirm` → `generate_3d` with `get_cost: true` to preflight → ask → submit → poll `job_status` with `sync: true` (~3 minutes).

## 4. Import

`.glb` needs `com.unity.cloud.gltfast` (6.19.0 installed). Drop the file in `Assets/Game/Art/Models/`, refresh, and it imports as GameObject + Mesh + Material + Texture2D on `Shader Graphs/glTF-pbrMetallicRoughness` — URP-compatible out of the box. Scale came out life-sized (1.81 m tall), no correction needed.

The glTF material is not a project material. Swap it for one that obeys `design/04` before the asset is anything but a test.

### Rigging round-trip loses the texture

Export the mesh to Blender, rig it, bring back an FBX — and the material arrives **with no maps at all**, even with `embed_textures=True`. The image is packed inside the `.blend`, so pull it from there rather than fighting the exporter:

```python
img = next(i for i in bpy.data.images if i.size[0] > 1)
img.filepath_raw = r"...\Assets\Game\Art\Models\<name>-albedo.png"
img.file_format = 'PNG'
img.save()
```

Then build a project material (URP/Lit, `_Smoothness` 0, `_Metallic` 0) and bind it with `importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Material_0"), mat)`.

Set the texture to `FilterMode.Point` — a PSX texture goes to mush under bilinear once the ASCII grid quantises it.

**Do not touch `materialLocation`.** `ModelImporterMaterialLocation.External` is obsolete in Unity 6 and triggers `An infinite import loop has been detected` between the FBX and its `.fbm` folder. Leave it at `InPrefab` and remap.

## 4b. Re-exporting after edits in Blender

- **The FBX exporter skips muted NLA tracks.** Export with them muted and the file arrives with **zero takes** — Unity shows no clips and no error. Unmute every track before `export_scene.fbx`.
- **Delete vertex groups whose bone is gone.** Renaming or removing bones leaves orphan groups that the exporter carries across as dead weights.
- **Clear `clipAnimations` on the importer before re-checking.** The `.meta` keeps the clip list from the previous file, complete with old take names like `ZombieRig|Walk`; it silently matches nothing. Set it to an empty array, reimport, then read `defaultClipAnimations` to see what the file really holds.
- **Rebuild the avatar after a bone change.** The stored `humanDescription` still maps bones that no longer exist, and the avatar comes back `isHuman = false`. Set `animationType` to `Generic`, reimport, then back to `Human` with `avatarSetup = CreateFromThisModel`.

## 5. Verify in engine, not in the asset preview

Two traps, both hit on the first run:

- **Do not spawn it in front of the camera** — the test scene has a monolith there and the character ends up inside it. Scan for a clear spot (`Physics.OverlapSphere` over a grid) and place it there.
- **`Unity_Camera_Capture` renders its own viewpoint**, not the Scene View you just framed. To see what you actually placed, render the game camera into a `RenderTexture` yourself, `ReadPixels`, write a PNG, and read that file. Restore the camera transform afterwards.
- **The mesh pivot is at its centre, not between the feet.** Setting the root to `y = 0` buries the character to the waist, and the half you can see reads as a broken rig — it cost a wrong diagnosis once. Always lift by `-renderer.bounds.min.y` after placing, and confirm `bounds.min.y == 0`.
- `AnimationClip.SampleAnimation` on a clip with root motion **teleports the object**. Pose first, then restore the transform.

That render goes through the ASCII pass, so it is the real answer to "does this character read in-game". Put it near a light before judging — an unlit corner tells you nothing.
