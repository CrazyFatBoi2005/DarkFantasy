"""Canine retarget in armature space (+Z up, -Y forward), with frame-locked planted pads.

For a different dog, call write_actions(rig, skin) in its own Blender master before the FBX export.
The bind and skin are left intact. Joint lengths, stance width and floor come from that individual.
Reference curves and attribution: canine_reference.py and canine-reference.csv.
"""
import csv
import math
from pathlib import Path

from mathutils import Matrix, Quaternion, Vector

from creatures import V, orient, transform_pose


# A stride is the distance from one paw touchdown to its next touchdown, not the swing excursion.
FRAMES = {"Idle":68, "IdleVariation":44, "Walk":20, "Trot":16, "Turn":25, "Inspect":42,
          "ReleaseReady":15, "PenIdle":94, "PenVariation":66, "NightReveal":21}
STRIDE = {"Walk":.48, "Trot":.64, "Turn":.25}
POSES = {}
with Path(__file__).with_name("canine-reference.csv").open() as stream:
    for row in csv.DictReader(stream):
        POSES.setdefault(row["gait"], []).append({k:float(v) for k,v in row.items() if k not in ("gait","fraction")})


def sample(gait, channel, u):
    rows = POSES[gait]
    t = (u % 1) * len(rows)
    i = int(t)
    return rows[i % len(rows)][channel] * (1 - t + i) + rows[(i+1) % len(rows)][channel] * (t - i)


def foot_phase(action, fore, side, u):
    trot = action == "Trot"
    # DogS: same-side fore follows hind by 6/42 at walk, 15/30 at trot.
    touch = (.5 if trot else 1/7) if fore else 0.
    if side < 0:
        touch += .5
    phase = (u - touch) % 1.
    duty = (.435 if fore else .49) if trot else (.593 if fore else .608)
    return phase, duty


def swing_fraction(action, fore, side, u):
    if action not in STRIDE:
        return 0.
    phase, duty = foot_phase(action,fore,side,u)
    return max(0., (phase-duty)/(1-duty))


class CanineFeet:
    def __init__(self, rig, skin, legs, reveal_strike=False):
        self.rig = rig
        self.legs = legs
        self.reveal_strike = reveal_strike
        skin_to_rig = rig.matrix_world.inverted() @ skin.matrix_world
        self.soles = {}
        for leg in legs:
            paw = rig.data.bones[leg.bones[-1]]
            group = skin.vertex_groups[paw.name].index
            # Keep actual vertices of each plantar surface for contact while the animated toes curl.
            vertices = [skin_to_rig @ v.co for v in skin.data.vertices if any(
                        w.group == group and w.weight > .53 for w in v.groups)]
            if not vertices:
                raise ValueError("No pad in " + paw.name)
            lowest = min(v.z for v in vertices)
            self.soles[leg.name] = [v - paw.head_local for v in vertices if v.z < lowest + .043]
        self.height = sum(rig.data.bones[leg.bones[0]].head_local.z for leg in legs) / 4
        self.scale = self.height / .479

    def pose(self, poses, action, u):
        from meshy_creatures import smooth, solve_knee
        gait = "Trot" if action == "Trot" else "Walk"
        moving = action in STRIDE
        for leg in self.legs:
            fore = leg.name.startswith("Fore")
            side = leg.side
            base = self.rig.data.bones
            upper, lower, paw = (base[leg.bones[0]],base[leg.bones[1]],base[leg.bones[-1]])
            upper_root = poses["Body"] @ base["Body"].matrix_local.inverted() @ upper.head_local
            height = self.scale
            phase, duty = foot_phase(action, fore, side, u)
            swing = swing_fraction(action, fore, side, u)
            # Feet track vertically under the hip/shoulder rather than tracing the donor's spread rest paws.
            toe_x = upper.head_local.x * (1.04 if fore else 1.07)
            reach = paw.head_local.y
            forward = lift = curl = 0.
            if moving:
                span = STRIDE[action] * duty
                if swing == 0:
                    forward = span * (.5 - phase / duty)
                else:
                    key = "fore_reach" if fore else "hind_reach"
                    low = sample(gait,key,duty)
                    high = sample(gait,key,0)
                    extent = (sample(gait,key,phase)-low) / (high-low)
                    forward = span * (max(-.22, min(1.2, extent)) - .5)
                    arc = math.sin(math.pi*swing) ** 1.52
                    lift = arc * ((.095 if fore else .082) if gait == "Walk" else (.145 if fore else .118)) * height
                    # Recorded hand flexion folds the fore paw during recovery; the pad settles flat before loading.
                    angle = sample(gait,"fore_hand" if fore else "hind_hock",phase)
                    curl = max(-56., min(14., (angle - (48 if fore else 24)) * (.68 if fore else .35))) * math.sin(math.pi*swing)
                if action == "Turn":
                    forward *= side
                if fore:
                    scapula = sample(gait,"scapula",phase)
                    upper_root.y -= .00165 * height * (scapula - (30 if gait == "Trot" else 26))
            elif action == "NightReveal" and self.reveal_strike:
                # Push off the hind pads, land the forefeet on the grille hit and step back.
                age = u * FRAMES[action] / 24
                offset = 0. if side > 0 else .025
                if fore:
                    lunge = smooth(.012 + offset, .18, age) * smooth(.53, .25, age)
                    forward = .125 * lunge
                    lift = .115 * smooth(.012 + offset, .085 + offset, age) * smooth(.23, .105 + offset, age)
                    lift += .072 * smooth(.29 + offset, .40 + offset, age) * smooth(.53 + offset, .415 + offset, age)
                    curl = -24 * lift / .115
                else:
                    thrust = smooth(.015 + offset, .12, age) * smooth(.41, .22, age)
                    forward = -.145 * thrust
                    lift = .093 * smooth(.09 + offset, .22 + offset, age) * smooth(.40 + offset, .25 + offset, age)
                    lift += .045 * smooth(.46 + offset, .56 + offset, age) * smooth(.72 + offset, .58 + offset, age)
            pitch = Quaternion((1,0,0),math.radians(-curl))
            floor = -min((pitch @ v).z for v in self.soles[leg.name])
            animal_paw = Vector((toe_x, reach-forward, floor+lift))
            # The elbow flexes behind the shoulder; the stifle flexes in front of the hip.
            pole = V(0, -1 if fore else 1, 0)
            joint_target = animal_paw
            if not fore:
                hock = base[leg.bones[2]]
                elevation = sample(gait,"hind_hock",phase) if moving else 12.
                theta = math.radians(elevation)
                # World-space metatarsus direction preserves the hock's digitigrade bend.
                hock_to_pad = V(0, math.sin(theta), -math.cos(theta)) * hock.length
                joint_target = animal_paw - hock_to_pad
            elbow, joint = solve_knee(upper_root, joint_target, upper.length, lower.length, pole)
            # Keep the sole on its recorded track. Scapula/pelvis translation absorbs the last
            # centimetres of extension instead of sliding a planted paw to the reach clamp.
            correction = joint_target - joint
            upper_root += correction
            elbow += correction
            joint += correction
            orient(self.rig,poses,upper.name,upper_root,elbow)
            orient(self.rig,poses,lower.name,elbow,joint)
            if not fore:
                orient(self.rig,poses,hock.name,joint,animal_paw)
            transform_pose(self.rig,poses,paw.name,pitch @ paw.matrix_local.to_quaternion(),animal_paw)


def write_actions(rig, skin, reveal_strike=False):
    """Author all ten compatible actions on a single named dog rig; use in a dedicated master."""
    import bpy
    from meshy_creatures import DOG, bone_layout, set_pose
    bone_layout(DOG)
    feet = CanineFeet(rig, skin, DOG.legs, reveal_strike)
    rig.animation_data_create()
    rig.animation_data.action = None
    for bone in rig.pose.bones:
        bone.rotation_mode = "QUATERNION"
    for name in FRAMES:
        old = bpy.data.actions.get(name)
        if old:
            if old.users > int(old.use_fake_user):
                raise ValueError("Action still used by a different actor: "+name)
            bpy.data.actions.remove(old)
    scene = bpy.context.scene
    scene.render.fps = 24
    for name, frames in FRAMES.items():
        action = bpy.data.actions.new(name)
        action.use_fake_user = True
        rig.animation_data.action = action
        for frame in range(frames+1):
            set_pose(DOG, rig, name, frame/frames, frames/24, feet)
            for bone in rig.pose.bones:
                if bone.name == "Floor":
                    continue
                for path in ("location","rotation_quaternion"):
                    bone.keyframe_insert(path, frame=frame+1, group=bone.name)
    rig.animation_data.action = None
    for bone in rig.pose.bones:
        bone.matrix_basis = Matrix.Identity(4)
    scene.frame_set(1)
    bpy.context.view_layer.update()
    return feet
