#!/usr/bin/env python3
"""
generate_medieval_villager.py
Generator prosedural deterministik untuk aset karakter 3D "Medieval Villager" (Pria & Wanita).
Menghasilkan file .glb (glTF 2.0 binary) valid dengan pivot di sendi + file *_manifest.json
yang 100% kompatibel dengan Unity (glTFast gratis) dan mudah dibaca Google Antigravity.

Penggunaan:
    python Tools/CharacterGen/generate_medieval_villager.py --variant both --outdir Assets/Art/Characters/MedievalVillager
"""

import argparse
import json
import math
import os
import struct


def srgb_to_linear(c: float) -> float:
    if c <= 0.04045:
        return c / 12.92
    return ((c + 0.055) / 1.055) ** 2.4


def hex_to_rgba(hex_str: str, alpha: float = 1.0):
    h = hex_str.lstrip("#")
    r = srgb_to_linear(int(h[0:2], 16) / 255.0)
    g = srgb_to_linear(int(h[2:4], 16) / 255.0)
    b = srgb_to_linear(int(h[4:6], 16) / 255.0)
    return [round(r, 6), round(g, 6), round(b, 6), alpha]


def vec_sub(a, b):
    return (a[0] - b[0], a[1] - b[1], a[2] - b[2])


def vec_cross(a, b):
    return (
        a[1] * b[2] - a[2] * b[1],
        a[2] * b[0] - a[0] * b[2],
        a[0] * b[1] - a[1] * b[0],
    )


def vec_norm(v):
    l = math.sqrt(v[0] * v[0] + v[1] * v[1] + v[2] * v[2])
    if l < 1e-12:
        return (0.0, 1.0, 0.0)
    return (v[0] / l, v[1] / l, v[2] / l)


def quat_from_axis_angle(axis, deg):
    rad = math.radians(deg)
    ax, ay, az = vec_norm(axis)
    s = math.sin(rad * 0.5)
    c = math.cos(rad * 0.5)
    return [round(ax * s, 6), round(ay * s, 6), round(az * s, 6), round(c, 6)]


def quat_mul(q1, q2):
    x1, y1, z1, w1 = q1
    x2, y2, z2, w2 = q2
    return [
        w1 * x2 + x1 * w2 + y1 * z2 - z1 * y2,
        w1 * y2 - x1 * z2 + y1 * w2 + z1 * x2,
        w1 * z2 + x1 * y2 - y1 * x2 + z1 * w2,
        w1 * w2 - x1 * x2 - y1 * y2 - z1 * z2,
    ]


def quat_rotate_vec(q, v):
    qx, qy, qz, qw = q
    vx, vy, vz = v
    tx = 2.0 * (qy * vz - qz * vy)
    ty = 2.0 * (qz * vx - qx * vz)
    tz = 2.0 * (qx * vy - qy * vx)
    return (
        vx + qw * tx + (qy * tz - qz * ty),
        vy + qw * ty + (qz * tx - qx * tz),
        vz + qw * tz + (qx * ty - qy * tx),
    )


class MeshBuilder:
    def __init__(self):
        # material_name -> list of triangles [(p0, p1, p2), ...]
        self.tris_by_mat = {}

    def add_tri(self, mat: str, p0, p1, p2):
        e1 = vec_sub(p1, p0)
        e2 = vec_sub(p2, p0)
        n = vec_cross(e1, e2)
        if (n[0] * n[0] + n[1] * n[1] + n[2] * n[2]) < 1e-16:
            return
        self.tris_by_mat.setdefault(mat, []).append((p0, p1, p2))

    def add_quad(self, mat: str, p0, p1, p2, p3):
        self.add_tri(mat, p0, p1, p2)
        self.add_tri(mat, p0, p2, p3)

    def frustum(self, mat: str, y0: float, y1: float, rx0: float, rz0: float, rx1: float, rz1: float,
                cx0: float = 0.0, cz0: float = 0.0, cx1: float = 0.0, cz1: float = 0.0,
                cap_bottom: bool = True, cap_top: bool = True):
        b0 = (cx0 - rx0, y0, cz0 - rz0)
        b1 = (cx0 + rx0, y0, cz0 - rz0)
        b2 = (cx0 + rx0, y0, cz0 + rz0)
        b3 = (cx0 - rx0, y0, cz0 + rz0)

        t0 = (cx1 - rx1, y1, cz1 - rz1)
        t1 = (cx1 + rx1, y1, cz1 - rz1)
        t2 = (cx1 + rx1, y1, cz1 + rz1)
        t3 = (cx1 - rx1, y1, cz1 + rz1)

        # Outward CCW faces
        self.add_quad(mat, b1, b0, t0, t1)  # -Z
        self.add_quad(mat, b2, b1, t1, t2)  # +X
        self.add_quad(mat, b3, b2, t2, t3)  # +Z
        self.add_quad(mat, b0, b3, t3, t0)  # -X
        if cap_bottom:
            self.add_quad(mat, b0, b1, b2, b3)  # -Y
        if cap_top:
            self.add_quad(mat, t3, t2, t1, t0)  # +Y

    def box(self, mat: str, cx: float, cy: float, cz: float, sx: float, sy: float, sz: float):
        self.frustum(mat, cy - sy * 0.5, cy + sy * 0.5,
                     sx * 0.5, sz * 0.5, sx * 0.5, sz * 0.5,
                     cx, cz, cx, cz, True, True)

    def stack(self, mat: str, sections, cap_bottom: bool = True, cap_top: bool = True):
        # sections: list of (y, rx, rz, cx, cz)
        for i in range(len(sections) - 1):
            y0, rx0, rz0, cx0, cz0 = sections[i]
            y1, rx1, rz1, cx1, cz1 = sections[i + 1]
            self.frustum(
                mat, y0, y1, rx0, rz0, rx1, rz1, cx0, cz0, cx1, cz1,
                cap_bottom=(cap_bottom and i == 0),
                cap_top=(cap_top and i == len(sections) - 2),
            )

    def cylinder(self, mat: str, y0: float, y1: float, rx0: float, rz0: float,
                 rx1: float = None, rz1: float = None, segs: int = 10,
                 cx0: float = 0.0, cz0: float = 0.0, cx1: float = 0.0, cz1: float = 0.0,
                 cap_bottom: bool = True, cap_top: bool = True):
        if rx1 is None:
            rx1 = rx0
        if rz1 is None:
            rz1 = rz0
        ring0 = []
        ring1 = []
        for i in range(segs):
            a = 2.0 * math.pi * i / segs
            ca, sa = math.cos(a), math.sin(a)
            ring0.append((cx0 + rx0 * ca, y0, cz0 + rz0 * sa))
            ring1.append((cx1 + rx1 * ca, y1, cz1 + rz1 * sa))
        for i in range(segs):
            j = (i + 1) % segs
            self.add_quad(mat, ring0[j], ring0[i], ring1[i], ring1[j])
        if cap_bottom:
            c0 = (cx0, y0, cz0)
            for i in range(segs):
                j = (i + 1) % segs
                self.add_tri(mat, c0, ring0[i], ring0[j])
        if cap_top:
            c1 = (cx1, y1, cz1)
            for i in range(segs):
                j = (i + 1) % segs
                self.add_tri(mat, c1, ring1[j], ring1[i])

    def ellipsoid(self, mat: str, cx: float, cy: float, cz: float,
                  rx: float, ry: float, rz: float, stacks: int = 8, slices: int = 12):
        grid = []
        for i in range(stacks + 1):
            phi = math.pi * i / stacks
            sp = math.sin(phi)
            cp = math.cos(phi)
            row = []
            for j in range(slices + 1):
                theta = 2.0 * math.pi * j / slices
                ct = math.cos(theta)
                st = math.sin(theta)
                row.append((cx + rx * sp * ct, cy + ry * cp, cz + rz * sp * st))
            grid.append(row)
        for i in range(stacks):
            for j in range(slices):
                p00 = grid[i][j]
                p10 = grid[i + 1][j]
                p11 = grid[i + 1][j + 1]
                p01 = grid[i][j + 1]
                self.add_quad(mat, p00, p01, p11, p10)


class Node:
    def __init__(self, name: str, translation=(0.0, 0.0, 0.0), rotation=(0.0, 0.0, 0.0, 1.0),
                 builder: MeshBuilder = None, role: str = "joint"):
        self.name = name
        self.translation = [round(float(x), 6) for x in translation]
        self.rotation = [round(float(x), 6) for x in rotation]
        self.builder = builder
        self.role = role
        self.children = []

    def add(self, child: "Node") -> "Node":
        self.children.append(child)
        return child


def make_palette(female: bool):
    return {
        "M_Linen_Tunic":   {"hex": "#9AA37B" if female else "#C2A36B", "metallic": 0.0, "roughness": 0.90},
        "M_Linen_Trim":    {"hex": "#6F7A55" if female else "#8A6F45", "metallic": 0.0, "roughness": 0.90},
        "M_Wool_Trousers": {"hex": "#5A5044", "metallic": 0.0, "roughness": 0.95},
        "M_Leather_Belt":  {"hex": "#4A3220", "metallic": 0.0, "roughness": 0.70},
        "M_Leather_Pouch": {"hex": "#6B4A2A", "metallic": 0.0, "roughness": 0.75},
        "M_Leather_Boots": {"hex": "#5C3D22", "metallic": 0.0, "roughness": 0.65},
        "M_Skin":          {"hex": "#DDA982", "metallic": 0.0, "roughness": 0.80},
        "M_Hair":          {"hex": "#5A3A1E" if female else "#3E2A18", "metallic": 0.0, "roughness": 0.85},
        "M_Eyes":          {"hex": "#201A14", "metallic": 0.0, "roughness": 0.40},
        "M_Metal_Buckle":  {"hex": "#B08D3E", "metallic": 0.85, "roughness": 0.35},
    }


def build_character(female: bool = False):
    s = 0.935 if female else 1.0
    hip_y = round(0.94 * s, 4)
    spine_dy = round(0.12 * s, 4)
    chest_dy = round(0.18 * s, 4)
    neck_dy = round(0.21 * s, 4)
    head_dy = round(0.07 * s, 4)

    shoulder_x = round((0.185 if female else 0.215), 4)
    shoulder_dy = round(0.17 * s, 4)
    upper_arm_len = round(0.27 * s, 4)
    lower_arm_len = round(0.25 * s, 4)

    hip_x = round((0.095 if female else 0.105), 4)
    thigh_len = round(0.44 * s, 4)
    shin_len = round(0.42 * s, 4)
    ankle_y = round(hip_y - thigh_len - shin_len, 4)

    root = Node("Root", (0.0, 0.0, 0.0), role="root")
    hips = root.add(Node("Hips", (0.0, hip_y, 0.0), role="joint"))
    spine = hips.add(Node("Spine", (0.0, spine_dy, 0.0), role="joint"))
    chest = spine.add(Node("Chest", (0.0, chest_dy, 0.0), role="joint"))

    # Torso_Tunic mesh attached to Chest
    torso_b = MeshBuilder()
    hem_y = -0.34 if female else -0.28
    waist_y = -0.14
    chest_y = 0.04
    sh_y = shoulder_dy + 0.02
    w_rx = 0.145 if female else 0.165
    w_rz = 0.095 if female else 0.110
    c_rx = 0.165 if female else 0.195
    c_rz = 0.115 if female else 0.125
    hem_rx = 0.215 if female else 0.185
    hem_rz = 0.145 if female else 0.125

    torso_b.stack("M_Linen_Tunic", [
        (hem_y, hem_rx, hem_rz, 0.0, 0.0),
        (waist_y, w_rx, w_rz, 0.0, 0.0),
        (chest_y, c_rx, c_rz, 0.0, 0.005),
        (sh_y, c_rx * 0.92, c_rz * 0.85, 0.0, 0.0),
    ])
    # Hem trim & collar
    torso_b.frustum("M_Linen_Trim", hem_y - 0.015, hem_y + 0.025,
                    hem_rx * 1.02, hem_rz * 1.02, hem_rx * 0.99, hem_rz * 0.99)
    torso_b.cylinder("M_Linen_Trim", sh_y - 0.01, sh_y + 0.025, 0.085, 0.085, 0.075, 0.075, segs=10)
    chest.add(Node("Torso_Tunic", (0.0, 0.0, 0.0), builder=torso_b, role="mesh"))

    # Neck & Head
    neck_b = MeshBuilder()
    neck_b.cylinder("M_Skin", -0.02, neck_dy + 0.04, 0.052, 0.052, 0.048, 0.048, segs=10)
    neck = chest.add(Node("Neck", (0.0, neck_dy, 0.0), builder=neck_b, role="joint"))

    head_b = MeshBuilder()
    head_b.ellipsoid("M_Skin", 0.0, 0.11, 0.005, 0.092, 0.112, 0.102, stacks=8, slices=12)
    # Nose (+Z forward)
    head_b.frustum("M_Skin", 0.085, 0.125, 0.014, 0.018, 0.009, 0.010, 0.0, 0.105, 0.0, 0.100)
    # Eyes
    head_b.box("M_Eyes", 0.034, 0.122, 0.096, 0.020, 0.014, 0.012)
    head_b.box("M_Eyes", -0.034, 0.122, 0.096, 0.020, 0.014, 0.012)
    # Hair
    head_b.ellipsoid("M_Hair", 0.0, 0.132, -0.012, 0.098, 0.105, 0.108, stacks=7, slices=12)
    if female:
        head_b.frustum("M_Hair", -0.14, 0.12, 0.075, 0.045, 0.092, 0.075, 0.0, -0.075, 0.0, -0.045)
    else:
        # Short beard
        head_b.frustum("M_Hair", 0.005, 0.075, 0.048, 0.042, 0.078, 0.068, 0.0, 0.032, 0.0, 0.025)
    neck.add(Node("Head", (0.0, head_dy, 0.0), builder=head_b, role="joint_mesh"))

    # Arms (Left = +X in glTF right-handed, converts cleanly in Unity glTFast)
    for side, sign in [("Left", 1.0), ("Right", -1.0)]:
        arm_b = MeshBuilder()
        arm_b.ellipsoid("M_Linen_Tunic", 0.0, -0.01, 0.0, 0.056, 0.056, 0.056, stacks=6, slices=10)
        arm_b.cylinder("M_Linen_Tunic", -upper_arm_len * 0.72, -0.01, 0.044, 0.044, 0.052, 0.052, segs=8)
        arm_b.cylinder("M_Skin", -upper_arm_len - 0.01, -upper_arm_len * 0.70, 0.036, 0.036, 0.040, 0.040, segs=8)
        arm_rot = quat_from_axis_angle((0.0, 0.0, 1.0), 8.0 * sign)
        arm = chest.add(Node(f"{side}Arm", (sign * shoulder_x, shoulder_dy, 0.0), arm_rot, builder=arm_b, role="joint_mesh"))

        larm_b = MeshBuilder()
        larm_b.cylinder("M_Skin", -lower_arm_len, 0.01, 0.030, 0.030, 0.036, 0.036, segs=8)
        larm = arm.add(Node(f"{side}LowerArm", (0.0, -upper_arm_len, 0.0), builder=larm_b, role="joint_mesh"))

        hand_b = MeshBuilder()
        hand_b.box("M_Skin", 0.0, -0.045, 0.005, 0.032, 0.085, 0.052)
        larm.add(Node(f"{side}Hand", (0.0, -lower_arm_len, 0.0), builder=hand_b, role="joint_mesh"))

    # Belt_Pouch attached to Hips
    belt_b = MeshBuilder()
    b_rx = w_rx * 1.04
    b_rz = w_rz * 1.06
    belt_b.cylinder("M_Leather_Belt", 0.01, 0.075, b_rx, b_rz, b_rx, b_rz, segs=12)
    belt_b.box("M_Metal_Buckle", 0.0, 0.042, b_rz + 0.006, 0.048, 0.048, 0.014)
    # Leather pouch on right hip (-X)
    belt_b.box("M_Leather_Pouch", -b_rx - 0.022, -0.025, 0.02, 0.045, 0.095, 0.075)
    belt_b.box("M_Leather_Belt", -b_rx - 0.024, 0.012, 0.02, 0.048, 0.025, 0.078)
    hips.add(Node("Belt_Pouch", (0.0, 0.0, 0.0), builder=belt_b, role="mesh"))

    # Legs & Boots
    for side, sign in [("Left", 1.0), ("Right", -1.0)]:
        leg_b = MeshBuilder()
        leg_b.cylinder("M_Wool_Trousers", -thigh_len, 0.02, 0.062, 0.065, 0.078, 0.082, segs=10)
        leg = hips.add(Node(f"{side}Leg", (sign * hip_x, 0.0, 0.0), builder=leg_b, role="joint_mesh"))

        lleg_b = MeshBuilder()
        lleg_b.cylinder("M_Wool_Trousers", -shin_len * 0.55, 0.01, 0.052, 0.055, 0.060, 0.062, segs=10)
        lleg = leg.add(Node(f"{side}LowerLeg", (0.0, -thigh_len, 0.0), builder=lleg_b, role="joint_mesh"))

        foot = lleg.add(Node(f"{side}Foot", (0.0, -shin_len, 0.0), role="joint"))

        boot_b = MeshBuilder()
        # Boot shaft up the shin + sole & toe box grounded cleanly at y = 0
        boot_b.cylinder("M_Leather_Boots", -ankle_y + 0.02, shin_len * 0.52, 0.054, 0.058, 0.060, 0.064, segs=10)
        boot_b.frustum("M_Leather_Boots", -ankle_y, -ankle_y + 0.048,
                       0.052, 0.095, 0.048, 0.085, 0.0, 0.035, 0.0, 0.030)
        foot.add(Node(f"Boot_{side}", (0.0, 0.0, 0.0), builder=boot_b, role="mesh"))

    return root


def export_glb_and_manifest(variant: str, outdir: str):
    female = (variant == "female")
    stem = "medieval_villager_female" if female else "medieval_villager"
    glb_path = os.path.join(outdir, f"{stem}.glb")
    manifest_path = os.path.join(outdir, f"{stem}_manifest.json")

    palette = make_palette(female)
    mat_names = list(palette.keys())
    mat_index_map = {name: idx for idx, name in enumerate(mat_names)}

    gltf_materials = []
    for name in mat_names:
        spec = palette[name]
        gltf_materials.append({
            "name": name,
            "pbrMetallicRoughness": {
                "baseColorFactor": hex_to_rgba(spec["hex"]),
                "metallicFactor": spec["metallic"],
                "roughnessFactor": spec["roughness"],
            },
            "doubleSided": False,
        })

    root = build_character(female=female)

    # Flatten nodes
    flat_nodes = []
    node_obj_list = []

    def collect_nodes(node: Node):
        idx = len(flat_nodes)
        entry = {
            "name": node.name,
            "translation": node.translation,
            "rotation": node.rotation,
        }
        flat_nodes.append(entry)
        node_obj_list.append(node)
        child_indices = []
        for ch in node.children:
            child_indices.append(collect_nodes(ch))
        if child_indices:
            entry["children"] = child_indices
        return idx

    root_idx = collect_nodes(root)

    # Pack binary buffers
    bin_chunks = bytearray()
    buffer_views = []
    accessors = []
    gltf_meshes = []
    total_tris = 0

    def append_buffer_data(raw_bytes: bytes, target: int = 34962):
        offset = len(bin_chunks)
        bin_chunks.extend(raw_bytes)
        while len(bin_chunks) % 4 != 0:
            bin_chunks.append(0)
        bv_idx = len(buffer_views)
        buffer_views.append({
            "buffer": 0,
            "byteOffset": offset,
            "byteLength": len(raw_bytes),
            "target": target,
        })
        return bv_idx

    for idx, node in enumerate(node_obj_list):
        if node.builder is None or not node.builder.tris_by_mat:
            continue
        primitives = []
        for mat_name, tris in node.builder.tris_by_mat.items():
            pos_data = bytearray()
            norm_data = bytearray()
            min_p = [float("inf"), float("inf"), float("inf")]
            max_p = [float("-inf"), float("-inf"), float("-inf")]
            vert_count = 0
            for p0, p1, p2 in tris:
                n = vec_norm(vec_cross(vec_sub(p1, p0), vec_sub(p2, p0)))
                for p in (p0, p1, p2):
                    pos_data.extend(struct.pack("<fff", p[0], p[1], p[2]))
                    norm_data.extend(struct.pack("<fff", n[0], n[1], n[2]))
                    for k in range(3):
                        if p[k] < min_p[k]:
                            min_p[k] = p[k]
                        if p[k] > max_p[k]:
                            max_p[k] = p[k]
                    vert_count += 1
                total_tris += 1

            pos_bv = append_buffer_data(bytes(pos_data))
            norm_bv = append_buffer_data(bytes(norm_data))

            pos_acc = len(accessors)
            accessors.append({
                "bufferView": pos_bv,
                "componentType": 5126,
                "count": vert_count,
                "type": "VEC3",
                "min": [round(x, 6) for x in min_p],
                "max": [round(x, 6) for x in max_p],
            })
            norm_acc = len(accessors)
            accessors.append({
                "bufferView": norm_bv,
                "componentType": 5126,
                "count": vert_count,
                "type": "VEC3",
            })
            primitives.append({
                "attributes": {"POSITION": pos_acc, "NORMAL": norm_acc},
                "material": mat_index_map[mat_name],
            })

        mesh_idx = len(gltf_meshes)
        gltf_meshes.append({"name": f"{node.name}_Mesh", "primitives": primitives})
        flat_nodes[idx]["mesh"] = mesh_idx

    # Compute world transforms & global bounds for manifest
    skeleton_manifest = []
    world_min = [float("inf"), float("inf"), float("inf")]
    world_max = [float("-inf"), float("-inf"), float("-inf")]

    def traverse_world(node: Node, parent_pos, parent_rot, parent_path):
        local_rot_world = quat_rotate_vec(parent_rot, node.translation)
        w_pos = (
            parent_pos[0] + local_rot_world[0],
            parent_pos[1] + local_rot_world[1],
            parent_pos[2] + local_rot_world[2],
        )
        w_rot = quat_mul(parent_rot, node.rotation)
        u_path = node.name if not parent_path else f"{parent_path}/{node.name}"

        mats_used = list(node.builder.tris_by_mat.keys()) if node.builder else []
        skeleton_manifest.append({
            "name": node.name,
            "unityPath": u_path,
            "role": node.role,
            "worldPivot": [round(w_pos[0], 4), round(w_pos[1], 4), round(w_pos[2], 4)],
            "materials": mats_used,
        })

        if node.builder:
            for tris in node.builder.tris_by_mat.values():
                for tri in tris:
                    for p in tri:
                        rp = quat_rotate_vec(w_rot, p)
                        wp = (w_pos[0] + rp[0], w_pos[1] + rp[1], w_pos[2] + rp[2])
                        for k in range(3):
                            if wp[k] < world_min[k]:
                                world_min[k] = wp[k]
                            if wp[k] > world_max[k]:
                                world_max[k] = wp[k]

        for ch in node.children:
            traverse_world(ch, w_pos, w_rot, u_path)

    traverse_world(root, (0.0, 0.0, 0.0), [0.0, 0.0, 0.0, 1.0], "")

    gltf_json = {
        "asset": {
            "version": "2.0",
            "generator": "generate_medieval_villager.py (CC0 Procedural Asset)",
        },
        "scene": 0,
        "scenes": [{"name": "MedievalVillagerScene", "nodes": [root_idx]}],
        "nodes": flat_nodes,
        "meshes": gltf_meshes,
        "materials": gltf_materials,
        "accessors": accessors,
        "bufferViews": buffer_views,
        "buffers": [{"byteLength": len(bin_chunks)}],
    }

    json_bytes = json.dumps(gltf_json, separators=(",", ":")).encode("utf-8")
    while len(json_bytes) % 4 != 0:
        json_bytes += b" "

    total_len = 12 + 8 + len(json_bytes) + 8 + len(bin_chunks)
    with open(glb_path, "wb") as f:
        f.write(struct.pack("<III", 0x46546C67, 2, total_len))
        f.write(struct.pack("<II", len(json_bytes), 0x4E4F534A))
        f.write(json_bytes)
        f.write(struct.pack("<II", len(bin_chunks), 0x004E4942))
        f.write(bin_chunks)

    manifest = {
        "assetName": stem,
        "variant": variant,
        "license": "CC0-1.0",
        "units": "1 unit = 1 meter",
        "coordinateSystem": {"up": "+Y", "forward": "+Z", "pivot": [0.0, 0.0, 0.0]},
        "triangleCount": total_tris,
        "boundsWorld": {
            "min": [round(x, 4) for x in world_min],
            "max": [round(x, 4) for x in world_max],
            "heightMeters": round(world_max[1] - world_min[1], 4),
        },
        "materials": palette,
        "skeleton": skeleton_manifest,
        "unity": {
            "recommendedImporter": "com.unity.cloud.gltfast",
            "setupScript": "Assets/Scripts/Characters/MedievalVillagerSetup.cs",
            "humanoidMappingOptional": {
                "Hips": "Hips",
                "Spine": "Spine",
                "Chest": "Chest",
                "Neck": "Neck",
                "Head": "Head",
                "LeftUpperArm": "LeftArm",
                "LeftLowerArm": "LeftLowerArm",
                "LeftHand": "LeftHand",
                "RightUpperArm": "RightArm",
                "RightLowerArm": "RightLowerArm",
                "RightHand": "RightHand",
                "LeftUpperLeg": "LeftLeg",
                "LeftLowerLeg": "LeftLowerLeg",
                "LeftFoot": "LeftFoot",
                "RightUpperLeg": "RightLeg",
                "RightLowerLeg": "RightLowerLeg",
                "RightFoot": "RightFoot",
            },
        },
    }
    with open(manifest_path, "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2)

    return glb_path, manifest_path, total_tris, manifest["boundsWorld"]["heightMeters"]


def main():
    parser = argparse.ArgumentParser(description="Generate Medieval Villager GLB + Manifest for Unity")
    parser.add_argument("--variant", choices=["male", "female", "both"], default="both")
    parser.add_argument("--outdir", default="Assets/Art/Characters/MedievalVillager")
    args = parser.parse_args()

    os.makedirs(args.outdir, exist_ok=True)
    variants = ["male", "female"] if args.variant == "both" else [args.variant]
    for v in variants:
        glb_p, man_p, tris, h = export_glb_and_manifest(v, args.outdir)
        print(f"[OK] {v}: {glb_p} ({tris} tris, tinggi {h} m) + {man_p}")


if __name__ == "__main__":
    main()
