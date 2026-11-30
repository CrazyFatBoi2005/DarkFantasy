"""Bind the selected Meshy lurcher and export its lower-conveyor game asset.

Input: normalized Meshy mesh, Blender +Z up, -Y forward, body length 1.58 m.
Run Blender with --python night_hound.py -- <normalized.blend> <asset-folder>.
The paid donor and its high-resolution map stay outside the project.
"""
import sys
from pathlib import Path

import bpy
from mathutils import Vector

ROOT = Path(__file__).resolve().parent
sys.path.insert(0, str(ROOT))
from canine_gaits import FRAMES, write_actions
from meshy_creatures import BODY, Creature, Leg, bind_skin, bone_layout, smooth

NAME = "NightBlinkHound"
DETAILS = [
    ("Neck", BODY, (0, .249, .65), (0, .47, .865)),
    ("Head", "Neck", (0, .448, .876), (0, .752, .827)),
    ("EarL", "Head", (.063, .437, .931), (.163, .487, .923)),
    ("EarR", "Head", (-.065, .469, .951), (-.096, .485, 1.03)),
    ("Tail01", BODY, (0, -.425, .724), (.003, -.591, .52)),
    ("Tail02", "Tail01", (.003, -.591, .52), (.004, -.704, .352)),
    ("Tail03", "Tail02", (.004, -.704, .352), (.008, -.78, .43)),
]
JOINTS = {
    "ForeL": ((.089, -.242, .678), (.105, -.210, .450), (.107, -.266, .073), (.105, -.312, .014)),
    "ForeR": ((-.082, -.247, .679), (-.093, -.204, .449), (-.096, -.269, .074), (-.098, -.319, .014)),
    "HindL": ((.070, .307, .754), (.097, .274, .504), (.099, .505, .263), (.101, .523, .066), (.101, .480, .015)),
    "HindR": ((-.081, .310, .754), (-.092, .280, .486), (-.095, .424, .263), (-.103, .387, .062), (-.105, .334, .015)),
}
HOUND = Creature(NAME, 1.58, 0., (0, -.02, .684), DETAILS, [
    Leg(name, 1 if name.endswith("L") else -1, tuple(Vector(point) for point in points), 0.)
    for name, points in JOINTS.items()
], (), 0., 0.)


def segment_distance(point, bone):
    _, start, end = bone
    vector = end - start
    fraction = max(0., min(1., (point - start).dot(vector) / vector.length_squared))
    return (point - start - fraction * vector).length


def weights(point, bones):
    x, y, z = point
    side = "L" if x >= 0 else "R"
    fore = y < 0.
    near_leg = next(leg for leg in HOUND.legs if leg.name == ("Fore" if fore else "Hind") + side)
    # Separate the tail from the nearby hind leg when their profiles overlap.
    tail_bones = ("Tail01", "Tail02", "Tail03")
    tail_distance = min(segment_distance(point, bones[name]) for name in tail_bones)
    tail = smooth(.411, .586, y) * smooth(.082, .023, tail_distance)
    neck = smooth(-.214, -.431, y) * smooth(.486, .638, z)
    head = smooth(-.396, -.498, y) * smooth(.742, .825, z)
    if side == "R":
        ear = smooth(.925, .996, z) * smooth(.023, .051, abs(x))
    else:
        ear = smooth(.885, .949, z) * smooth(.068, .125, abs(x))
    limb = smooth(.659 if fore else .755, .459 if fore else .506, z)
    limb *= smooth(.022, .067, abs(x))
    limb *= smooth(.151, .073, min(segment_distance(point, bones[name]) for name in near_leg.bones))
    if z < .073:
        limb = 1.
    remainder = 1. - tail
    result = {BODY: remainder * (1. - limb) * (1. - neck),
              "Neck": remainder * (1. - limb) * neck * (1. - head),
              "Head": remainder * (1. - limb) * neck * head * (1. - ear),
              "Ear" + side: remainder * (1. - limb) * neck * head * ear}
    tail_mid = smooth(.554, .641, y)
    tail_end = smooth(.662, .731, y)
    for name, weight in zip(tail_bones, (1. - tail_mid, tail_mid * (1. - tail_end), tail_end)):
        result[name] = tail * weight
    limb *= remainder
    paw = near_leg.bones[-1]
    paw_weight = smooth(.138, .059, z)
    result[paw] = limb * paw_weight
    # Blend the remaining influence around each anatomical joint by distance to its segment.
    chain = near_leg.bones[:-1]
    inverse = [(segment_distance(point, bones[name]) + .055) ** -5 for name in chain]
    total = sum(inverse)
    for name, value in zip(chain, inverse):
        result[name] = limb * (1. - paw_weight) * value / total
    return result


def build(source, output):
    bpy.ops.wm.open_mainfile(filepath=str(source))
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    skin, = (item for item in scene.objects if item.type == "MESH")
    skin.name = NAME + "Skin"
    node_tree = skin.data.materials[0].node_tree
    shader = next(node for node in node_tree.nodes if node.type == "BSDF_PRINCIPLED")
    texture = shader.inputs["Base Color"].links[0].from_node
    atlas = texture.image
    atlas.scale(64, 64)
    atlas.filepath_raw = str(output / (NAME + ".png"))
    atlas.file_format = "PNG"
    atlas.save()
    if atlas.packed_file:
        atlas.unpack(method="REMOVE")
    atlas.pack()
    texture.interpolation = "Closest"
    for material_input in ("Metallic", "Roughness", "Normal"):
        for link in list(shader.inputs[material_input].links):
            node_tree.links.remove(link)
    shader.inputs["Metallic"].default_value = 0.
    shader.inputs["Roughness"].default_value = .85

    bones = bone_layout(HOUND)
    rig, influence, _ = bind_skin(skin, HOUND, bones, [weights(v.co, bones) for v in skin.data.vertices])
    print("Bone influence:", influence)
    write_actions(rig, skin, reveal_strike=True)
    scene.frame_start = 1
    scene.frame_end = max(FRAMES.values()) + 1
    skin.select_set(True)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(ROOT / (NAME + ".blend")), compress=True)
    bpy.ops.export_scene.fbx(filepath=str(output / (NAME + ".fbx")), use_selection=True,
        object_types={"ARMATURE", "MESH"}, axis_forward="-Z", axis_up="Y", apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_UNITS", add_leaf_bones=False, use_mesh_modifiers=False,
        bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
        bake_anim_force_startend_keying=True, bake_anim_simplify_factor=.006, path_mode="STRIP")


if __name__ == "__main__":
    build(*(Path(arg).resolve() for arg in sys.argv[sys.argv.index("--") + 1:]))
