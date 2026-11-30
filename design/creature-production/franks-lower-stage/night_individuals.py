"""Author delivery 6 and 7 skins from the existing production masters.
Run from any directory with blender -b --factory-startup -P night_individuals.py.
Only geometry and a 64 × 64 albedo are exported. The Unity variants inherit the original rig, clips and controller.
"""
from math import cos, radians, sin
from pathlib import Path

import bmesh
import bpy
from mathutils import Matrix, Vector

MASTERS = Path(__file__).resolve().parent
OUT = MASTERS.parents[2] / "Assets/Game/Art/LowerConveyorCreatures"


def swatch(uvs, face, u, v):
    for loop in face.loops:
        loop[uvs].uv = (u / 64, v / 64)


def reshape_bird(model, bm, uvs, deform):
    # A snapped comb: collapse the crown to a short uneven ridge; spread its broken edges out sideways.
    for vertex in bm.verts:
        x, y, z = vertex.co
        if z > .842 and y < -.305:
            stump = .24 if y < -.52 or -.465 < y < -.40 else .045
            vertex.co.z = .842 + (z - .842) * stump
            vertex.co.x = x * 1.46 - max(0, z - .842) * .20
        elif y > .21:
            # The snake-like tip is gone. The remaining tail stem supports the short display fan.
            depth = y - .21
            vertex.co.y = .21 + depth * .48
            vertex.co.x *= 1.0 - min(.8, depth * 1.5)
            vertex.co.z += depth * .38

    # Thick folded feathers, scored across the tips, follow the tail chain as a group.
    # A light stripe crosses the whole fan, legible from either side of a barred enclosure.
    bone = model.vertex_groups["Tail2"].index
    for order, angle in enumerate((-57, -31, 0, 31, 57)):
        a = radians(angle)
        direction = Vector((sin(a) * .44, cos(a) * .39, .40 - .045 * abs(order - 2)))
        base = Vector(((order - 2) * .022, .267, .243))
        lateral = Vector((cos(a), -sin(a), 0))
        left, right, ridge = [], [], []
        for t, width in ((0, .012), (.49, .073), (.68, .087), (.85, .077), (1., .048)):
            p = base + direction * t
            row = [bm.verts.new(v) for v in (p-lateral*width, p+lateral*width, p+Vector((0,-.016,.015)))]
            for vertex in row:
                vertex[deform][bone] = 1
            left.append(row[0])
            right.append(row[1])
            ridge.append(row[2])
        for i in range(4):
            # Closed three-sided wedge so the backlit quill remains visible from the pen aisle.
            for verts, tex in (([left[i], left[i+1], ridge[i+1], ridge[i]], 58),
                               ([ridge[i], ridge[i+1], right[i+1], right[i]], 54),
                               ([right[i], right[i+1], left[i+1], left[i]], 54)):
                face = bm.faces.new(verts)
                swatch(uvs, face, tex if i in (0, 2) else 62, 6)
        swatch(uvs, bm.faces.new((left[-1], right[-1], ridge[-1])), 54, 6)

    # A matching broad shoulder bar is visible head-on while the fan sits behind the body.
    for face in bm.faces:
        x, y, z = face.calc_center_median()
        if abs(x) > .12 and -.27 < y < .09 and .31 < z < .64:
            if abs(z - (.52 + y * .44)) < .065:
                swatch(uvs, face, 58, 6)


def reshape_dog(model, bm, uvs):
    # Keep all eye-relief UVs. The donor coat occupies rows 4..63, small eye parts use swatches below them.
    for face in bm.faces:
        if max(loop[uvs].uv.y for loop in face.loops) <= 4/64:
            continue
        x, y, z = face.calc_center_median()
        forward = -y
        if .485 < forward < .766 and .49 < z < .775:
            # Angular pale blaze down the bridge, across the eyebrows and down one cheek.
            brow = abs(z - (.725 - .61 * abs(x) - .22 * (forward - .53))) < .046
            blaze = abs(x - .009) < .043 and z > .583
            jaw = x > .035 and abs(z - (.53 + (forward - .53) * .65)) < .045
            if brow or blaze or jaw:
                swatch(uvs, face, 58 if face.normal.z > .23 else 54, 2)
        # A broken pale shoulder band gives the profile a second unmistakable large marking.
        elif -.32 < y < -.07 and z > .37 and abs((-y) - (.18 + (z-.48)*.38)) < .048:
            swatch(uvs, face, 54, 2)

    for vertex in bm.verts:
        x, y, z = vertex.co
        if x > .023 and z > .70 and y < -.44:
            ear = max(0, z - .70)
            vertex.co.z -= ear * (.94 if y < -.559 else .70)
            vertex.co.x += ear * .44
            vertex.co.y += ear * .26
        # Sink the whole head, leaving the jaws and eyes in register. Raise the shoulders into a hunch.
        if y < -.25 and z > .34:
            fraction = min(1.,(-y-.25)/.25) * min(1.,(z-.34)/.16)
            vertex.co.z -= .094 * fraction
            vertex.co.y += .035 * fraction
        elif -.25 < y < .20 and z > .44:
            withers = max(0, 1-abs(y+.105)/.31) * min(1.,(z-.44)/.18)
            vertex.co.z += .145 * withers
            vertex.co.x *= 1.0 + .15 * withers


def author(species):
    bpy.ops.wm.open_mainfile(filepath=str(MASTERS/(species+".blend")))
    model = next(o for o in bpy.context.scene.objects if o.type == "MESH")
    rig = model.parent
    rig.animation_data_clear()
    for pb in rig.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)
    bpy.context.view_layer.update()

    bm = bmesh.new()
    bm.from_mesh(model.data)
    uvs = bm.loops.layers.uv.active
    bird = species == "Cockatrice"
    if bird:
        reshape_bird(model, bm, uvs, bm.verts.layers.deform.active)
    else:
        reshape_dog(model, bm, uvs)
    bm.normal_update()
    bm.to_mesh(model.data)
    bm.free()

    texture = next(n for n in model.data.materials[0].node_tree.nodes if n.type == 'TEX_IMAGE')
    # These three compact swatches occupy unused texels below the donor's painted islands.
    image = texture.image.copy()
    rgba = list(image.pixels)
    for base_x, color in ((52,(.69,.66,.56)), (56,(.91,.87,.73)), (60,(.17,.16,.19))):
        for y in range(4 if bird else 0, 8 if bird else 4):
            for x in range(base_x, base_x + 4):
                offset = (y*64+x)*4
                rgba[offset:offset+4] = (*color,1)
    image.pixels[:] = rgba
    image.filepath_raw = str(OUT/(species+"Night.png"))
    image.file_format = 'PNG'
    image.save()
    texture.image = image

    bpy.ops.object.select_all(action="DESELECT")
    rig.select_set(True)
    model.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(filepath=str(OUT/(species+"Night.fbx")), use_selection=True,
        object_types={"ARMATURE","MESH"}, axis_forward="-Z", axis_up="Y",
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", add_leaf_bones=False,
        use_mesh_modifiers=False, bake_anim=False, path_mode="STRIP")


if __name__ == "__main__":
    for name in ("Cockatrice", "BlinkDog"):
        author(name)
