"""Build the two mesh-only cargo donors with Blender 5.2.

blender -b --python meshy_creatures.py -- meshy-sources <game output> <master output>
"""
from dataclasses import dataclass
import json
import math
from pathlib import Path
import sys

import bpy
from mathutils import Matrix, Quaternion, Vector
from mathutils.bvhtree import BVHTree
import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
from creatures import V, axis_quat, orient, peak, smooth, transform_pose

FLOOR = "Floor"
BODY = "Body"
ATLAS_SIZE = 64
FPS = 24

@dataclass
class Leg:
    name: str
    side: int
    rest: tuple
    gait_phase: float
    bones: tuple = ()

@dataclass
class Creature:
    name: str
    length: float
    longitudinal_center: float
    body: tuple
    details: list
    legs: list
    frames: tuple
    stride: float
    lift: float

DOG = Creature(
    "BlinkDog", 1.62, .003, (0, -.08, .447),
    [("Neck", BODY, (0, .249, .456), (0, .488, .568)),
     ("Head", "Neck", (0, .457, .565), (0, .756, .611)),
     ("Tail01", BODY, (0, -.437, .475), (0, -.572, .352)),
     ("Tail02", "Tail01", (0, -.572, .352), (0, -.705, .371)),
     ("Tail03", "Tail02", (0, -.705, .371), (0, -.785, .512))],
    [], (68, 44, 30, 25), .215, .074,
)
LIZARD = Creature(
    "Basilisk", 1.54, -.088, (0, -.07, .177),
    [("Head", BODY, (0, .338, .179), (0, .573, .179)),
     ("Tail01", BODY, (0, -.386, .136), (0, -.565, .111)),
     ("Tail02", "Tail01", (0, -.565, .111), (0, -.739, .093)),
     ("Tail03", "Tail02", (0, -.739, .093), (0, -.909, .102))],
    [], (82, 54, 27, 31), .143, .039,
)

for ending, side, offset in (("L", 1, 0.), ("R", -1, .5)):
    DOG.details.append(("Ear" + ending, "Head", (.055 * side, .506, .704), (.092 * side, .520, .829)))
    DOG.legs += [
        Leg("Fore" + ending, side, tuple(V(x * side, y, z) for x, y, z in
            ((.132, .339, .493), (.159, .280, .282), (.207, .329, .050), (.221, .413, .020))), (.15 + offset) % 1),
        Leg("Hind" + ending, side, tuple(V(x * side, y, z) for x, y, z in
            ((.114, -.243, .465), (.129, -.223, .273), (.145, -.322, .182),
             (.177, -.302, .055), (.184, -.225, .016))), (.65 + offset) % 1),
    ]
    for index, points in enumerate((
        ((.069, .333, .147), (.148, .303, .075), (.141, .327, .023), (.146, .380, .013)),
        ((.064, .109, .139), (.126, .059, .074), (.138, .064, .020), (.143, .109, .011)),
        ((.059, -.118, .131), (.121, -.174, .072), (.130, -.169, .022), (.138, -.121, .010)),
        ((.047, -.318, .125), (.105, -.386, .068), (.123, -.380, .023), (.126, -.338, .010)),
    )):
        LIZARD.legs.append(
            Leg(f"Leg{index + 1}{ending}", side,
                tuple(V(x * side, y, z) for x, y, z in points),
                (offset + .17 * index) % 1)
        )

COLORS = {
    "dog_eye_slate": "302628", "dog_iris": "927348", "dog_pupil": "19181a",
    "dog_glint": "d1b992", "lizard_socket": "494434", "lizard_sclera": "9b8150",
    "lizard_iris": "a88c4c", "lizard_pupil": "252224", "lizard_lip": "554d3a",
    "lizard_lid": "786f51", "lizard_lid_light": "928369",
}

def read_source(source, creature):
    bpy.ops.import_scene.fbx(filepath=str(source))
    source_meshes = [ob for ob in bpy.data.objects if ob.type == "MESH"]
    if len(source_meshes) != 1:
        raise ValueError(f"{source.name} should contain precisely one donor mesh")
    donor = source_meshes[0]
    donor.data.calc_loop_triangles()
    vertices = [donor.matrix_world @ vert.co for vert in donor.data.vertices]
    faces = [tuple(triangle.vertices) for triangle in donor.data.loop_triangles]
    floor = min(point.z for point in vertices)
    scale = creature.length / (max(p.y for p in vertices) - min(p.y for p in vertices))
    vertices = [Vector((p.x * scale, (p.y - creature.longitudinal_center) * scale, (p.z - floor) * scale)) for p in vertices]
    bpy.data.objects.remove(donor, do_unlink=True)
    return vertices, faces

def bone_layout(creature):
    base = V(*creature.body)
    bones = {FLOOR: (None, Vector(), Vector((0, 0, .08))),
             BODY: (FLOOR, base, base + V(0, .2, .014))}
    for name, parent, start, tip in creature.details:
        bones[name] = (parent, V(*start), V(*tip))
    for leg in creature.legs:
        suffixes = ("Upper", "Lower", "Paw") if len(leg.rest) == 4 else ("Upper", "Lower", "Hock", "Paw")
        leg.bones = tuple(leg.name + suffix for suffix in suffixes)
        for index, name in enumerate(leg.bones):
            parent = BODY if index == 0 else leg.bones[index - 1]
            bones[name] = (parent, leg.rest[index], leg.rest[index + 1])
    return bones

def nearest_position(point, leg):
    nearest = float("inf")
    coordinate = 0.
    traveled = 0.
    for a, b in zip(leg.rest, leg.rest[1:]):
        segment = b - a
        part = max(0., min(1., (point - a).dot(segment) / segment.length_squared))
        distance = (point - (a + segment * part)).length_squared
        if distance < nearest:
            nearest = distance
            coordinate = traveled + part * segment.length
        traveled += segment.length
    return nearest, coordinate

def vertex_weights(creature, point):
    x, z = abs(point.x), point.z
    y = -point.y
    side = 1 if point.x >= 0 else -1
    closest = min(((nearest_position(point, leg), leg) for leg in creature.legs if leg.side == side),
                  key=lambda entry: entry[0][0])
    (distance2, arc), leg = closest
    if creature is DOG:
        leg_height = smooth(.473, .298, z)
        leg_amount = leg_height * smooth(.037, .103, x) * smooth(.185, .088, math.sqrt(distance2))
        tail = smooth(-.423, -.556, y)
        neck = smooth(.236, .439, y) * smooth(.260, .456, z)
        head = smooth(.457, .567, y) * smooth(.457, .549, z)
        ear = smooth(.693, .781, z) * smooth(.025, .072, x)
        neutral = {BODY: max(0., 1. - neck - tail), "Neck": neck * (1. - head),
                   "Head": neck * head * (1. - ear), ("EarL" if side == 1 else "EarR"): neck * head * ear}
        # Ear bases also extend behind the inboard eye socket.
        if ear > 0. and y > .436:
            neutral[("EarL" if side == 1 else "EarR")] = max(neutral[("EarL" if side == 1 else "EarR")], ear)
            neutral["Head"] = max(neutral["Head"], 1. - ear)
        tail_joints = (-.559, -.690, -.765)
    else:
        leg_amount = smooth(.169, .103, z) * smooth(.035, .080, x) * smooth(.111, .054, math.sqrt(distance2))
        tail = smooth(-.375, -.514, y)
        head = smooth(.349, .457, y)
        neutral = {BODY: max(0., 1. - head - tail), "Head": head}
        tail_joints = (-.522, -.666, -.752)
    tail_middle = smooth(tail_joints[0], tail_joints[1], y)
    tail_end = smooth(tail_joints[1], tail_joints[2], y)
    neutral.update(Tail01=tail * (1. - tail_middle), Tail02=tail * tail_middle * (1. - tail_end), Tail03=tail * tail_middle * tail_end)
    weights = {bone: weight * (1. - leg_amount) for bone, weight in neutral.items()}
    traveled = 0.
    remaining = leg_amount
    for index, bone in enumerate(leg.bones):
        if index == len(leg.bones) - 1:
            weights[bone] = remaining
        else:
            length = (leg.rest[index + 1] - leg.rest[index]).length
            traveled += length
            blend = min(length * .27, .039 if creature is DOG else .022)
            next_amount = remaining * smooth(traveled - blend, traveled + blend, arc)
            weights[bone] = remaining - next_amount
            remaining = next_amount
    if creature is LIZARD and leg_amount > .8:
        planted_sole = smooth(.035,.009,z)
        for bone in leg.bones[:-1]:
            transfer = weights[bone] * planted_sole
            weights[bone] -= transfer
            weights[leg.bones[-1]] += transfer
    return weights

class Surface:
    def __init__(self, vertices, faces, weights):
        self.vertices = vertices
        self.faces = faces
        self.weights = weights
        self.donor_faces = len(faces)
        self.colors = []
        self.donor = BVHTree.FromPolygons(vertices, faces, all_triangles=True)

    def add(self, vertices, faces, colors, bone):
        start = len(self.vertices)
        self.vertices.extend(vertices)
        self.faces.extend(tuple(start + i for i in face) for face in faces)
        self.weights.extend({bone: 1.} for _ in vertices)
        self.colors.extend(colors if isinstance(colors, list) else [colors] * len(faces))

    def point(self, side, y, z):
        hit, normal, _, _ = self.donor.ray_cast(V(.28 * side, y, z), V(-side, 0, 0), .29)
        if hit is None or normal.x * side < .2:
            raise ValueError(f"Eye marker misses visible face: {side}, {y}, {z}")
        return hit, normal

def eye_disc(surface, center, normal, width, height, layers, person, segments=10):
    """An integrated inset socket and pixel-colored iris with no runtime material layers."""
    horizontal = Vector((0, 0, 1)).cross(normal).normalized()
    vertical = normal.cross(horizontal).normalized()
    vertices, faces, colors = [], [], []
    for radius, depth, _ in layers:
        for index in range(segments):
            phase = index * math.tau / segments
            vertices.append(center + (horizontal * (math.cos(phase) * width) + vertical * (math.sin(phase) * height)) * radius
                            + normal * depth)
    for ring in range(len(layers) - 1):
        for j in range(segments):
            a = ring * segments + j
            b = ring * segments + (j + 1) % segments
            faces.append((a, b, b + segments, a + segments))
            colors.append(layers[ring][2])
    faces.append(tuple(range((len(layers) - 1) * segments, len(layers) * segments)))
    colors.append(layers[-1][2])
    surface.add(vertices, faces, colors, person)
    return horizontal, vertical

def add_facial_features(creature, surface, bones):
    for side, ending in ((1, "L"), (-1, "R")):
        y, z = (.608, .657) if creature is DOG else (.502, .181)
        center, outer = surface.point(side, y, z)
        if creature is DOG:
            normal = (outer + V(.88 * side, .38, .07)).normalized()
            x, up = eye_disc(surface, center, normal, .022, .016,
               [(1, -.003, "dog_eye_slate"), (.76, .003, "dog_iris"), (.43, .007, "dog_pupil")], "Head")
            eye_disc(surface, center + up * .004 + x * .003, normal, .0041, .0032,
                     [(1, .0075, "dog_glint")], "Head", segments=6)
        else:
            normal = V(.97 * side, .17, .04).normalized()
            center += normal * .007
            x, up = eye_disc(surface, center, normal, .043, .033,
               [(1.11, -.008, "lizard_socket"), (.91, .009, "lizard_sclera"),
                (.56, .017, "lizard_iris"), (.30, .021, "lizard_pupil")], "Head", segments=12)
            name = "UpperLid" + ending
            pivot = center - normal * .002
            bones[name] = ("Head", pivot, pivot + x * .043)
            lid_shell(surface, pivot, normal, x, up, name)

def lid_shell(surface, pivot, normal, x, up, bone):
    # Model the fellow eye and upper lid separately so the cap can sweep down over the iris.
    vertices, faces, colors = [], [], []
    for angle in (13, 23, 47, 76, 101, 134, 161, 174):
        roll = math.radians(angle)
        for across in (-1, -.85, -.58, -.29, 0, .29, .58, .85, 1):
            radius = math.sqrt(max(.005, 1 - (across * .998) ** 2))
            vertices.append(pivot + x * (.047 * across) + radius * (normal * (.031 * math.cos(roll)) + up * (.039 * math.sin(roll))))
    columns = 9
    rows = len(vertices) // columns
    for a in range(rows - 1):
        for b in range(columns - 1):
            i = a * columns + b
            faces.append((i, i + 1, i + 1 + columns, i + columns))
            colors.append("lizard_lip" if a == 0 else "lizard_lid_light" if a in (1, 2) else "lizard_lid")
    surface.add(vertices, faces, colors, bone)

def linear_color(code):
    srgba = []
    for start in (0, 2, 4):
        fraction = int(code[start:start+2], 16) / 255
        srgba.append(fraction / 12.92 if fraction <= .04045 else ((fraction + .055) / 1.055) ** 2.4)
    return np.array(srgba, np.float32)

def mix(a, b, factor):
    return a * (1. - factor) + b * factor

PAINT = {key: linear_color(value) for key, value in {
    "dog_dark": "5d4b43", "dog_back": "776154", "dog_copper": "97714e", "dog_light": "bd9b73",
    "dog_cream": "c7aa82", "dog_ear": "9b756c", "dog_nose": "3e3535", "dog_claw": "605647",
    "scale_dark": "565540", "scale_moss": "74735b", "scale_olive": "868368", "scale_sand": "a49473",
    "scale_belly": "b29b74", "scale_crest": "99917a", "scale_nostril": "504638",
}.items()}

def paint_point(creature, point, normal):
    x, y, z = abs(point[0]), -point[1], point[2]
    coarse = .6 * math.sin(43 * y + 2.4 * math.cos(21 * x + 9 * z)) + .4 * math.sin(38 * z - 17 * x)
    coarse2 = math.sin(67 * y + 27 * x - 31 * z) * math.cos(76 * z + 34 * x)
    if creature is DOG:
        warm = mix(PAINT["dog_copper"], PAINT["dog_light"], smooth(.14, .27, x) * .56)
        saddle = smooth(.435 + .016 * coarse, .52 + .014 * coarse, z)
        saddle *= smooth(-.58, -.36, y) * smooth(.48, .35, y)
        color = mix(warm, mix(PAINT["dog_back"], PAINT["dog_dark"], .6 + .22 * coarse), saddle)
        belly = smooth(.423 + .019 * coarse, .322, z) * smooth(.27, .09, y) * smooth(-.426, -.24, y)
        bib = smooth(.16, .41, y) * smooth(.616 + .025 * coarse, .49, z) * smooth(.22, .08, x)
        paws = smooth(.274 + .035 * coarse, .05, z) * .94
        muzzle = smooth(.57 + .015 * coarse, .71, y) * smooth(.68, .602, z)
        cheek = smooth(.48, .57, y) * smooth(.654 + .016 * coarse, .612, z) * smooth(.49, .55, z)
        tail = smooth(-.58, -.802, y) * (smooth(.30, .435, z) * .54 + .42)
        color = mix(color, PAINT["dog_cream"], min(1., max(belly, bib, paws, muzzle, cheek, tail)))
        color = mix(color, PAINT["dog_nose"], smooth(.767, .797, y) * smooth(.56, .59, z))
        ear = smooth(.708, .777, z) * smooth(.05, .074, x)
        color = mix(color, PAINT["dog_dark"], ear * (.47 + .27 * coarse))
        inner = smooth(.683, .750, z) * smooth(.110, .071, x) * smooth(.045, .075, x)
        color = mix(color, PAINT["dog_ear"], inner * smooth(.08, .52, -normal[1]))
        claw = smooth(.041, .013, z) * max(smooth(.372, .418, y), smooth(-.252, -.221, y) * smooth(-.195, -.224, y))
        color = mix(color, PAINT["dog_claw"], claw * (.73 + .12 * coarse))
        return color * (1. + .048 * coarse2)
    armor = mix(PAINT["scale_moss"], PAINT["scale_olive"], .50 + .29 * coarse)
    patches = coarse + .31 * math.sin(91 * y - 39 * x + 55 * z)
    armor = mix(armor, PAINT["scale_dark"], smooth(.19, .73, patches) * .62)
    armor = mix(armor, PAINT["scale_sand"], smooth(-.25, -.69, patches) * .59)
    belly = smooth(.151 + .014 * coarse, .08, z)
    throat = smooth(.40, .529, y) * smooth(.206 + .01 * coarse, .144, z)
    limb = smooth(.101, .021, z) * (.68 + .12 * coarse)
    color = mix(armor, PAINT["scale_belly"], min(.93, max(belly * .72, throat, limb)))
    crest = smooth(.206 + min(.041, max(0., y) * .11), .294, z)
    color = mix(color, PAINT["scale_crest"], crest * (.71 + .14 * coarse))
    nostril = smooth(.571, .604, y) * smooth(.19, .174, z) * smooth(.15, .164, z)
    color = mix(color, PAINT["scale_nostril"], nostril * smooth(.016, .050, x))
    return color * (1. + .055 * coarse2)

def atlas_mesh(creature, surface, output):
    """Pack the mesh-only donor, then paint in model space into that UV map."""
    mesh = bpy.data.meshes.new(creature.name + "Geometry")
    mesh.from_pydata(surface.vertices, [], surface.faces)
    mesh.update()
    model = bpy.data.objects.new(creature.name + "Skin", mesh)
    bpy.context.collection.objects.link(model)
    bpy.context.view_layer.objects.active = model
    model.select_set(True)
    mesh.uv_layers.new(name="UVMap")
    for poly in mesh.polygons:
        poly.select = poly.index < surface.donor_faces
    bpy.context.scene.tool_settings.mesh_select_mode = (False, False, True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(65), island_margin=.008, area_weight=.28)
    bpy.ops.uv.pack_islands(rotate=True, rotate_method="ANY", margin_method="FRACTION", margin=.016, shape_method="CONCAVE")
    bpy.ops.object.mode_set(mode="OBJECT")
    uvlayer = mesh.uv_layers.active
    for poly in tuple(mesh.polygons)[:surface.donor_faces]:
        for index in poly.loop_indices:
            u, v = uvlayer.data[index].uv
            uvlayer.data[index].uv = ((2 + 60*u)/64, (6 + 56*v)/64)
    shades = np.zeros((64, 64, 4), dtype=np.float32)
    shades[..., 3] = 1
    edges = np.full((64, 64), -np.inf, dtype=np.float32)
    for poly in tuple(mesh.polygons)[:surface.donor_faces]:
        loops = list(poly.loop_indices)
        face_uv = np.array([uvlayer.data[index].uv[:] for index in loops]) * 64 - .5
        point_a, point_b, point_c = face_uv
        matrix = np.array((point_b - point_a, point_c - point_a)).T
        if abs(np.linalg.det(matrix)) < 1e-7:
            continue
        inverse = np.linalg.inv(matrix)
        points = np.array([surface.vertices[i][:] for i in poly.vertices])
        extents = np.linalg.norm(matrix, axis=0)
        for r in range(max(4, math.floor(min(face_uv[:, 1]) - 2)), min(64, math.ceil(max(face_uv[:, 1]) + 2))):
            for c in range(max(0, math.floor(min(face_uv[:, 0]) - 2)), min(64, math.ceil(max(face_uv[:, 0]) + 2))):
                b, d = inverse @ (np.array([c, r]) - point_a)
                weights = np.array([1 - b - d, b, d])
                edge = min(weights) * min(extents)
                if edge < max(-1.45, edges[r, c]):
                    continue
                weights = np.clip(weights, 0, 1)
                point = weights @ points / np.sum(weights)
                shades[r, c, :3] = paint_point(creature, point, poly.normal)
                edges[r, c] = edge
    painted = np.isfinite(edges)
    for _ in range(10):
        new_values = shades.copy()
        updated = painted.copy()
        for axis, shift in ((0, 1), (0, -1), (1, 1), (1, -1)):
            additions = np.roll(painted, shift, axis=axis) & ~updated
            additions[:4] = False
            if axis == 0:
                additions[0 if shift == 1 else -1, :] = False
            else:
                additions[:, 0 if shift == 1 else -1] = False
            new_values[additions] = np.roll(shades, shift, axis=axis)[additions]
            updated |= additions
        shades, painted = new_values, updated
    for i, code in enumerate(COLORS.values()):
        shades[:4, i*5:i*5+5, :3] = linear_color(code)
    swatches = {color: (i*5 + 2.5, 2.) for i, color in enumerate(COLORS)}
    for poly, name in zip(tuple(mesh.polygons)[surface.donor_faces:], surface.colors):
        u, v = swatches[name]
        for index in poly.loop_indices:
            uvlayer.data[index].uv = (u/64, v/64)
    image = bpy.data.images.new(creature.name + "_Atlas", ATLAS_SIZE, ATLAS_SIZE, alpha=False)
    # This is a byte image. The PNG needs sRGB encoded texels while the blends above are linear.
    rgb = np.clip(shades[..., :3], 0., 1.)
    shades[..., :3] = np.where(rgb <= .0031308, rgb * 12.92, 1.055 * rgb ** (1 / 2.4) - .055)
    image.pixels.foreach_set(shades.ravel())
    image.filepath_raw = str(output / (creature.name + ".png"))
    image.file_format = "PNG"
    image.save()
    image.pack()
    image.filepath_raw = "//" + creature.name + ".png"
    material = bpy.data.materials.new(creature.name + "_Atlas")
    material.use_nodes = True
    texture = material.node_tree.nodes.new("ShaderNodeTexImage")
    texture.image = image
    texture.interpolation = "Closest"
    shader = material.node_tree.nodes.get("Principled BSDF")
    shader.inputs["Roughness"].default_value = .88
    material.node_tree.links.new(texture.outputs["Color"], shader.inputs["Base Color"])
    mesh.materials.append(material)
    return model

def bind_skin(model, creature, bones, weights):
    bpy.ops.object.select_all(action="DESELECT")
    armature = bpy.data.armatures.new(creature.name + "Skeleton")
    rig = bpy.data.objects.new(creature.name + "Rig", armature)
    bpy.context.collection.objects.link(rig)
    rig.show_in_front = True
    rig.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    for name, (parent, head, tail) in bones.items():
        bone = armature.edit_bones.new(name)
        bone.head, bone.tail = head, tail
        if parent is not None:
            bone.parent = armature.edit_bones[parent]
    bpy.ops.object.mode_set(mode="OBJECT")
    model.parent = rig
    modifier = model.modifiers.new("GenericSkin", "ARMATURE")
    modifier.object = rig
    groups = {name: model.vertex_groups.new(name=name) for name in bones if name != FLOOR}
    counts = {name: 0 for name in groups}
    assigned = []
    for index, entry in enumerate(weights):
        best = sorted(((name, value) for name, value in entry.items() if value >= .004), key=lambda pair: -pair[1])[:4]
        total = sum(value for _, value in best)
        if total < .003:
            raise ValueError(f"{creature.name}: unweighted vertex {index}")
        for name, value in best:
            groups[name].add([index], value / total, "REPLACE")
            if value / total > .09:
                counts[name] += 1
        assigned.append(best[0][0])
    if any(count == 0 for count in counts.values()):
        raise ValueError(f"{creature.name}: unused bones in skin {counts}")
    for pose_bone in rig.pose.bones:
        pose_bone.rotation_mode = "QUATERNION"
    return rig, counts, assigned

def solve_knee(hip, target, a, b, ik_hint):
    ray = target - hip
    direction = ray.normalized()
    distance = max(abs(a - b) + .0003, min(a + b - .0003, ray.length))
    delta = (a*a - b*b + distance*distance) / (2*distance)
    lateral = (ik_hint - direction * ik_hint.dot(direction)).normalized()
    knee = hip + direction * delta + lateral * math.sqrt(max(0., a*a - delta*delta))
    return knee, hip + direction * distance

def pose_leg(rig, poses, leg, paw_target, lift):
    names = leg.bones
    upper = rig.data.bones[names[0]]
    lower = rig.data.bones[names[1]]
    paw = rig.data.bones[names[-1]]
    hip = poses[BODY] @ rig.data.bones[BODY].matrix_local.inverted() @ upper.head_local
    if len(names) == 4:
        hock = rig.data.bones[names[2]]
        bend = hock.head_local - paw.head_local + V(0, -.012 * lift, .008 * lift)
        bend = bend.normalized() * hock.length
        target = paw_target + bend
    else:
        target = paw_target
    rest_toward = (lower.tail_local - upper.head_local).normalized()
    hint = lower.head_local - upper.head_local
    hint = hint - rest_toward * hint.dot(rest_toward)
    knee, joint = solve_knee(hip, target, upper.length, lower.length, hint)
    orient(rig, poses, names[0], hip, knee)
    orient(rig, poses, names[1], knee, joint)
    if len(names) == 4:
        paw_target = joint + (paw_target - joint).normalized() * hock.length
        orient(rig, poses, names[2], joint, paw_target)
    else:
        paw_target = joint
    transform_pose(rig, poses, names[-1], paw.matrix_local.to_quaternion(), paw_target)

def limb_progress(u, leg, creature, turn):
    duty = .66 if creature is DOG else .72
    phase = (u + leg.gait_phase) % 1
    stride = creature.stride * (.62 if turn else 1.)
    if phase < duty:
        reach = .5 - phase / duty
        lift = 0.
    else:
        swing = (phase - duty) / (1. - duty)
        reach = -.5 + smooth(0., 1., swing)
        lift = math.sin(math.pi * swing) ** 1.15
    step_direction = leg.side if turn else 1
    side_motion = leg.side * (.010 if turn else .004) * lift
    return V(side_motion, reach * stride * step_direction, lift * creature.lift), lift

def blink(u, peak, span):
    distance = abs(u - peak) / span
    return math.cos(math.pi * distance / 2) ** 2 if distance < 1 else 0.

def new_species_action(creature, action, age, actions):
    """Position changes are applied before the leg solve so planted toes stay put."""
    body = Vector()
    neck = Vector()
    open_lid = 0.
    if creature is DOG:
        if action == "Inspect":
            sniff = peak(age,.50,.28)
            acknowledge = peak(age,.87,.61)
            neck = V(0,.040*sniff,.019*sniff)
            actions["Neck"] = (9*sniff,0,-11*acknowledge)
            actions["Head"] = (-8*sniff,5*acknowledge,-16*acknowledge)
            actions["EarL"] = (21*peak(age,.39,.28),-7*acknowledge,1.)
            actions["EarR"] = (4*sniff,2*acknowledge,-3.)
        elif action == "ReleaseReady":
            bow = peak(age,.32,.31)
            body = V(0,.040*bow,-.030*bow)
            neck = V(0,.035*bow,-.032*bow)
            actions["Neck"] = (20*bow,0,0)
            actions["Head"] = (20*bow,3*bow,5*bow)
            actions["EarR"] = (4*bow,0,0)
        elif action == "PenIdle":
            actions["Tail01"] = (0,0,4*math.sin(age*2.3))
            actions["Tail02"] = (0,0,7*math.sin(age*2.3-.52))
            actions["Tail03"] = (0,0,5*math.sin(age*2.3-.82))
        elif action == "PenVariation":
            shake_envelope = peak(age,1.04,.58)
            shake = math.sin(math.tau*(age-.47)*2.8) * shake_envelope
            look = peak(age,2.07,.53)
            body = V(.015*shake,0,-.016*shake_envelope)
            actions["Neck"] = (4*shake_envelope,13*shake,10*shake)
            actions["Head"] = (0,21*shake,-16*shake+9*look)
            actions["EarL"] = (14*shake,10*shake,11*shake)
            actions["EarR"] = (-14*shake,10*shake,-11*shake)
            actions["Tail01"] = (0,0,-12*shake)
            actions["Tail02"] = (3*shake,0,-14*shake)
        elif action == "NightReveal":
            alert = peak(age,.19,.20)
            hold = peak(age,.50,.45)
            body = V(0,.015*hold,-.026*alert)
            neck = V(0,.036*alert,.027*alert)
            actions["Neck"] = (-11*alert,0,16*alert)
            actions["Head"] = (-8*hold,3*hold,19*alert)
            actions["EarL"] = (22*hold,0,0)
            actions["EarR"] = (18*hold,0,0)
    else:
        if action == "Inspect":
            open_lid = -17*peak(age,.75,.65)
            look = peak(age,.91,.79)
            actions["Head"] = (-6*look,3*look,-25*look)
            body = V(-.010*look,0,-.008*look)
        elif action == "ReleaseReady":
            listen = peak(age,.34,.31)
            body = V(0,.017*listen,-.006*listen)
            actions["Head"] = (4*listen,0,5*listen)
            actions["Tail01"] = (0,0,-7*listen)
            actions["Tail02"] = (0,0,-4*peak(age,.43,.23))
        elif action == "PenIdle":
            actions["Head"] = (1.2*math.sin(age*1.5),0,4*math.sin(age*1.5))
        elif action == "PenVariation":
            crouch = peak(age,1.04,.91)
            lift = peak(age,2.04,.57)
            body = V(-.013*crouch,0,-.040*crouch)
            actions["Head"] = (11*crouch-13*lift,5*crouch,13*crouch)
            actions["Tail01"] = (4*crouch,0,-11*crouch)
            actions["Tail02"] = (5*crouch,0,-8*crouch)
            actions["Tail03"] = (2*crouch,0,-5*crouch)
            open_lid = 53*crouch-12*lift
    return body, neck, open_lid


def set_pose(creature, rig, action, u, duration, canine_feet=None):
    phase = math.tau * u
    swing = math.sin(phase)
    moving = action in ("Walk", "Trot", "Turn")
    turn = action == "Turn"
    variation = action == "IdleVariation"
    body = rig.pose.bones[BODY]
    poses = {}
    transform_pose(rig, poses, FLOOR)
    if creature is DOG:
        amount = .010 if moving else .004
        drape = axis_quat(body, (1.10 * swing, .95 * math.sin(phase + .53), .85 * swing))
        neck_yaw = (-13 * blink(u,.40,.38) + 8 * blink(u,.70,.23)) if variation else ((11. if turn else 2.) * swing)
        actions = {
            "Neck": (3. * math.cos(phase) if moving else 1.3 * swing, 0, neck_yaw * .45),
            "Head": (math.sin(phase * 2) * (2.7 if moving else 1.0) + (7 * blink(u,.40,.24) if variation else 0.),
                     1.3 * swing, neck_yaw),
            "EarL": ((17 * blink(u,.33,.11)) if variation else (1.9 * swing), 1.8 * math.cos(phase), 4.3 * swing),
            "EarR": ((-10 * blink(u,.58,.13)) if variation else (1.5 * math.sin(phase + .8)), 1.9 * swing, -3.7 * swing),
            "Tail01": (4.2 * swing, 0, (10 if variation else 5.5) * swing),
            "Tail02": (2.1 * swing, 0, (12 if variation else 6.) * math.sin(phase - .43)),
            "Tail03": (3.7 * math.sin(phase - .37), 0, (13 if variation else 6.2) * math.sin(phase - .68)),
        }
    else:
        amount = .006 if moving else .003
        show_flank = 0.
        if action == "Inspect":
            show_flank = 14 * peak(u*duration,.91,.79)
        drape = axis_quat(body, (1.12 * swing, .82 * math.sin(phase+.53), 1.25 * swing + show_flank))
        head_yaw = (-15 * blink(u,.37,.31) + 10 * blink(u,.74,.21)) if variation else (9 if turn else 2.5) * swing
        actions = {"Head": (1.2 * swing + (6 * blink(u,.52,.37) if variation else 0.), 1.7 * swing, head_yaw),
                   "Tail01": (1.33 * swing, 0, (8.4 if moving else 4.7) * swing),
                   "Tail02": (1.2 * swing, 0, (9.2 if moving else 5.4) * math.sin(phase-.41)),
                   "Tail03": (.97 * swing, 0, (8.4 if moving else 5.2) * math.sin(phase-.76))}
    response, neck_offset, lid_change = new_species_action(creature, action, u*duration, actions)
    settle = .012 if creature is LIZARD and moving else .0055
    transform_pose(rig, poses, BODY, body.bone.matrix_local.to_quaternion() @ drape, body.bone.head_local +
                   V((.009 if creature is DOG else .005) * swing, 0, -settle - amount * (.5 + .5*math.cos(phase*2))) + response)
    for bone, *_ in creature.details:
        pb = rig.pose.bones[bone]
        rotation = axis_quat(pb, actions[bone])
        if bone == "Neck" and neck_offset.length_squared > 0:
            rest = poses[BODY] @ pb.parent.bone.matrix_local.inverted() @ pb.bone.matrix_local
            transform_pose(rig, poses, bone, rest.to_quaternion()@rotation, rest.translation+neck_offset)
        else:
            transform_pose(rig, poses, bone, rotation)
    if creature is LIZARD:
        for ending, delay in (("L", 0.), ("R", .028)):
            closed = blink(u, .47 + delay, .076) if variation else (.13 * (1. + swing) if moving else blink(u,.76+delay,.065))
            transform_pose(rig, poses, "UpperLid" + ending, Quaternion((0, 1, 0), math.radians(69 * closed + lid_change)))
    if canine_feet is not None:
        canine_feet.pose(poses, action, u)
        return
    for leg in creature.legs:
        displacement, lifting = limb_progress(u, leg, creature, turn) if moving else (Vector(), 0.)
        target = rig.data.bones[leg.bones[-1]].head_local + displacement
        if creature is LIZARD and action == "Inspect":
            # One pair at a time realigns under the torso as it offers the player its flank.
            pair_delay = (int(leg.name[3]) - 1) * .05
            adjustment = peak(u*duration,.51+pair_delay,.23)
            if adjustment > 0:
                rotate = Quaternion((0,0,1),math.radians(8*adjustment))
                target = rotate @ target + V(0,0,.014*adjustment)
        pose_leg(rig, poses, leg, target, lifting)

def box(vertices):
    return [[round(f(p[i] for p in vertices), 4) for i in range(3)] for f in (min, max)]

def unity(points):
    return [(p.x, p.z, -p.y) for p in points]

def contact_groups(creature, model, assigned):
    ground = {}
    for leg in creature.legs:
        indices = [i for i, bone in enumerate(assigned)
                   if bone == leg.bones[-1] and model.data.vertices[i].co.z <= .04]
        if not indices:
            raise ValueError("No lowest contact vertices for " + leg.name)
        floor = min(model.data.vertices[i].co.z for i in indices)
        ground[leg.name] = [i for i in indices if model.data.vertices[i].co.z < floor + .013]
    return ground

def animate_and_export(creature, model, rig, assigned, output, masters):
    scene = bpy.context.scene
    names = ("Idle", "IdleVariation", "Walk", "Turn", "Inspect", "ReleaseReady", "PenIdle", "PenVariation")
    frame_counts = creature.frames + (42, 15, 94, 66)
    canine_feet = None
    if creature is DOG:
        from canine_gaits import CanineFeet, FRAMES
        names, frame_counts = tuple(FRAMES), tuple(FRAMES.values())
        canine_feet = CanineFeet(rig, model, creature.legs)
    contacts = contact_groups(creature, model, assigned)
    metrics = {"rest": box(unity([v.co for v in model.data.vertices])), "clips": {}}
    rig.animation_data_create()
    for name, frames in zip(names, frame_counts):
        action = bpy.data.actions.new(name)
        action.use_fake_user = True
        rig.animation_data.action = action
        for frame in range(1, frames+2):
            set_pose(creature, rig, name, (frame - 1) / frames, frames / FPS, canine_feet)
            for bone in rig.pose.bones:
                if bone.name == FLOOR:
                    continue
                for path in ("location", "rotation_quaternion"):
                    bone.keyframe_insert(data_path=path, frame=frame, group=bone.name)
        scene.frame_start = 1
        scene.frame_end = frames + 1
        points = []
        support_heights = {leg.name: [] for leg in creature.legs}
        swing_heights = {leg.name: [] for leg in creature.legs}
        for frame in range(1, frames+2):
            scene.frame_set(frame)
            evaluated = model.evaluated_get(bpy.context.evaluated_depsgraph_get()).data
            points.extend(unity([v.co for v in evaluated.vertices]))
            for leg in creature.legs:
                min_height = min(evaluated.vertices[i].co.z for i in contacts[leg.name])
                if canine_feet:
                    from canine_gaits import swing_fraction
                    lift = swing_fraction(name, leg.name.startswith("Fore"), leg.side, (frame - 1)/frames)
                else:
                    lift = limb_progress((frame - 1)/frames, leg, creature, name == "Turn")[1] if name in ("Walk","Turn") else 0
                (support_heights if lift < .005 else swing_heights)[leg.name].append(min_height)
        metrics["clips"][name] = {
            "seconds": round(frames / FPS, 4),
            "bounds": box([Vector(p) for p in points]),
            "supportY": {leg: [round(min(heights), 4), round(max(heights), 4)] for leg, heights in support_heights.items()},
            "swingMaxY": {leg: round(max(heights), 4) for leg, heights in swing_heights.items() if heights},
        }
    rig.animation_data.action = None
    for bone in rig.pose.bones:
        bone.matrix_basis = Matrix.Identity(4)
    scene.frame_set(1)
    scene.frame_end = max(frame_counts) + 1
    bpy.context.view_layer.update()
    model.select_set(True)
    bpy.ops.wm.save_as_mainfile(filepath=str(masters / (creature.name + ".blend")), compress=True)
    bpy.ops.export_scene.fbx(filepath=str(output / (creature.name + ".fbx")), use_selection=True, object_types={"ARMATURE", "MESH"},
        axis_forward="-Z", axis_up="Y", apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", add_leaf_bones=False,
        use_mesh_modifiers=False, bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
        bake_anim_force_startend_keying=True, bake_anim_simplify_factor=.006, path_mode="STRIP")
    model.data.calc_loop_triangles()
    metrics.update(triangles=len(model.data.loop_triangles), vertices=len(model.data.vertices),
                   bones=len(rig.data.bones), contactVertices={key: len(values) for key, values in contacts.items()})
    return metrics

def build(creature, donor_dir, output, masters):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.render.fps = FPS
    vertices, faces = read_source(donor_dir / (creature.name + ".fbx"), creature)
    bones = bone_layout(creature)
    surface = Surface(vertices, faces, [vertex_weights(creature, point) for point in vertices])
    add_facial_features(creature, surface, bones)
    model = atlas_mesh(creature, surface, output)
    rig, weights, assigned = bind_skin(model, creature, bones, surface.weights)
    result = animate_and_export(creature, model, rig, assigned, output, masters)
    result["donorTriangles"] = surface.donor_faces
    result["weightedVerticesByBone"] = weights
    return result

def main():
    folders = tuple(Path(p).resolve() for p in sys.argv[sys.argv.index("--")+1:])
    donor_dir, output, masters = folders
    for directory in (output, masters):
        directory.mkdir(parents=True, exist_ok=True)
    result = {}
    for creature in (DOG, LIZARD):
        result[creature.name] = build(creature, donor_dir, output, masters)
    (masters / "meshy-measurements.json").write_text(json.dumps(result, indent=2) + "\n")

if __name__ == "__main__":
    main()
