#!/usr/bin/env python3
"""
Aethervale: Realm & Harvest - Fantasy Creatures Generator (Fixed Multi-Primitive Rigid GLB)
Generates 4 unique fantasy creatures as GLB files for Unity 6 URP (glTFast):
1. Feather-Gryphon (creature_feather_gryphon.glb)
2. Mooncalf (creature_mooncalf.glb)
3. Sylvan Spirit-Stag (creature_sylvan_stag.glb)
4. Runic Mossback Tortoise (creature_aether_tortoise.glb)
"""

import argparse
import json
import math
import os
import struct
import zipfile
from dataclasses import dataclass, field
from typing import Dict, List, Optional, Tuple


@dataclass
class Vec3:
    x: float = 0.0
    y: float = 0.0
    z: float = 0.0

    def __add__(self, other: "Vec3") -> "Vec3":
        return Vec3(self.x + other.x, self.y + other.y, self.z + other.z)

    def __sub__(self, other: "Vec3") -> "Vec3":
        return Vec3(self.x - other.x, self.y - other.y, self.z - other.z)

    def __mul__(self, scalar: float) -> "Vec3":
        return Vec3(self.x * scalar, self.y * scalar, self.z * scalar)

    def length(self) -> float:
        return math.sqrt(self.x * self.x + self.y * self.y + self.z * self.z)

    def normalized(self) -> "Vec3":
        l = self.length()
        if l > 1e-8:
            return Vec3(self.x / l, self.y / l, self.z / l)
        return Vec3(0.0, 1.0, 0.0)


class Mat4:
    def __init__(self):
        self.m = [[1.0 if i == j else 0.0 for j in range(4)] for i in range(4)]

    @staticmethod
    def identity() -> "Mat4":
        return Mat4()

    @staticmethod
    def translation(x: float, y: float, z: float) -> "Mat4":
        m = Mat4()
        m.m[0][3] = x
        m.m[1][3] = y
        m.m[2][3] = z
        return m

    @staticmethod
    def rotation_x(angle: float) -> "Mat4":
        m = Mat4()
        c, s = math.cos(angle), math.sin(angle)
        m.m[1][1] = c
        m.m[1][2] = -s
        m.m[2][1] = s
        m.m[2][2] = c
        return m

    @staticmethod
    def rotation_y(angle: float) -> "Mat4":
        m = Mat4()
        c, s = math.cos(angle), math.sin(angle)
        m.m[0][0] = c
        m.m[0][2] = s
        m.m[2][0] = -s
        m.m[2][2] = c
        return m

    @staticmethod
    def rotation_z(angle: float) -> "Mat4":
        m = Mat4()
        c, s = math.cos(angle), math.sin(angle)
        m.m[0][0] = c
        m.m[0][1] = -s
        m.m[1][0] = s
        m.m[1][1] = c
        return m

    @staticmethod
    def scale(x: float, y: float, z: float) -> "Mat4":
        m = Mat4()
        m.m[0][0] = x
        m.m[1][1] = y
        m.m[2][2] = z
        return m

    def __mul__(self, other: "Mat4") -> "Mat4":
        result = Mat4()
        for i in range(4):
            for j in range(4):
                result.m[i][j] = sum(self.m[i][k] * other.m[k][j] for k in range(4))
        return result

    def transform_point(self, v: Vec3) -> Vec3:
        x = self.m[0][0] * v.x + self.m[0][1] * v.y + self.m[0][2] * v.z + self.m[0][3]
        y = self.m[1][0] * v.x + self.m[1][1] * v.y + self.m[1][2] * v.z + self.m[1][3]
        z = self.m[2][0] * v.x + self.m[2][1] * v.y + self.m[2][2] * v.z + self.m[2][3]
        return Vec3(x, y, z)

    def transform_direction(self, v: Vec3) -> Vec3:
        x = self.m[0][0] * v.x + self.m[0][1] * v.y + self.m[0][2] * v.z
        y = self.m[1][0] * v.x + self.m[1][1] * v.y + self.m[1][2] * v.z
        z = self.m[2][0] * v.x + self.m[2][1] * v.y + self.m[2][2] * v.z
        return Vec3(x, y, z)


@dataclass
class Vertex:
    position: Vec3
    normal: Vec3


@dataclass
class Mesh:
    vertices: List[Vertex] = field(default_factory=list)
    indices: List[int] = field(default_factory=list)

    def triangle_count(self) -> int:
        return len(self.indices) // 3

    def transform(self, matrix: Mat4):
        for v in self.vertices:
            v.position = matrix.transform_point(v.position)
            v.normal = matrix.transform_direction(v.normal).normalized()

    def merge(self, other: "Mesh"):
        offset = len(self.vertices)
        self.vertices.extend(other.vertices)
        self.indices.extend([i + offset for i in other.indices])


def make_box(width: float, height: float, depth: float) -> Mesh:
    w, h, d = width / 2.0, height / 2.0, depth / 2.0
    vertices = [
        Vertex(Vec3(-w, -h,  d), Vec3( 0,  0,  1)), Vertex(Vec3( w, -h,  d), Vec3( 0,  0,  1)),
        Vertex(Vec3( w,  h,  d), Vec3( 0,  0,  1)), Vertex(Vec3(-w,  h,  d), Vec3( 0,  0,  1)),
        Vertex(Vec3( w, -h, -d), Vec3( 0,  0, -1)), Vertex(Vec3(-w, -h, -d), Vec3( 0,  0, -1)),
        Vertex(Vec3(-w,  h, -d), Vec3( 0,  0, -1)), Vertex(Vec3( w,  h, -d), Vec3( 0,  0, -1)),
        Vertex(Vec3(-w,  h,  d), Vec3( 0,  1,  0)), Vertex(Vec3( w,  h,  d), Vec3( 0,  1,  0)),
        Vertex(Vec3( w,  h, -d), Vec3( 0,  1,  0)), Vertex(Vec3(-w,  h, -d), Vec3( 0,  1,  0)),
        Vertex(Vec3(-w, -h, -d), Vec3( 0, -1,  0)), Vertex(Vec3( w, -h, -d), Vec3( 0, -1,  0)),
        Vertex(Vec3( w, -h,  d), Vec3( 0, -1,  0)), Vertex(Vec3(-w, -h,  d), Vec3( 0, -1,  0)),
        Vertex(Vec3( w, -h,  d), Vec3( 1,  0,  0)), Vertex(Vec3( w, -h, -d), Vec3( 1,  0,  0)),
        Vertex(Vec3( w,  h, -d), Vec3( 1,  0,  0)), Vertex(Vec3( w,  h,  d), Vec3( 1,  0,  0)),
        Vertex(Vec3(-w, -h, -d), Vec3(-1,  0,  0)), Vertex(Vec3(-w, -h,  d), Vec3(-1,  0,  0)),
        Vertex(Vec3(-w,  h,  d), Vec3(-1,  0,  0)), Vertex(Vec3(-w,  h, -d), Vec3(-1,  0,  0)),
    ]
    indices = [
        0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7,
        8, 9, 10, 8, 10, 11, 12, 13, 14, 12, 14, 15,
        16, 17, 18, 16, 18, 19, 20, 21, 22, 20, 22, 23,
    ]
    return Mesh(vertices, indices)


def make_cylinder(radius: float, height: float, segments: int = 12) -> Mesh:
    vertices: List[Vertex] = []
    indices: List[int] = []
    h = height / 2.0

    for i in range(segments):
        angle = 2.0 * math.pi * i / segments
        x, z = math.cos(angle) * radius, math.sin(angle) * radius
        normal = Vec3(math.cos(angle), 0.0, math.sin(angle))
        vertices.append(Vertex(Vec3(x, -h, z), normal))
        vertices.append(Vertex(Vec3(x,  h, z), normal))

    for i in range(segments):
        i0, i1 = i * 2, i * 2 + 1
        i2, i3 = ((i + 1) % segments) * 2, ((i + 1) % segments) * 2 + 1
        indices.extend([i0, i2, i1, i1, i2, i3])

    top_center = len(vertices)
    vertices.append(Vertex(Vec3(0.0, h, 0.0), Vec3(0.0, 1.0, 0.0)))
    top_start = len(vertices)
    for i in range(segments):
        angle = 2.0 * math.pi * i / segments
        vertices.append(Vertex(Vec3(math.cos(angle) * radius, h, math.sin(angle) * radius), Vec3(0.0, 1.0, 0.0)))
    for i in range(segments):
        indices.extend([top_center, top_start + (i + 1) % segments, top_start + i])

    bot_center = len(vertices)
    vertices.append(Vertex(Vec3(0.0, -h, 0.0), Vec3(0.0, -1.0, 0.0)))
    bot_start = len(vertices)
    for i in range(segments):
        angle = 2.0 * math.pi * i / segments
        vertices.append(Vertex(Vec3(math.cos(angle) * radius, -h, math.sin(angle) * radius), Vec3(0.0, -1.0, 0.0)))
    for i in range(segments):
        indices.extend([bot_center, bot_start + i, bot_start + (i + 1) % segments])

    return Mesh(vertices, indices)


def make_sphere(radius: float, segments: int = 12, rings: int = 8) -> Mesh:
    vertices: List[Vertex] = []
    indices: List[int] = []
    for ring in range(rings + 1):
        phi = math.pi * ring / rings
        y = math.cos(phi) * radius
        for seg in range(segments):
            theta = 2.0 * math.pi * seg / segments
            x = math.sin(phi) * math.cos(theta) * radius
            z = math.sin(phi) * math.sin(theta) * radius
            vertices.append(Vertex(Vec3(x, y, z), Vec3(x, y, z).normalized()))

    for ring in range(rings):
        for seg in range(segments):
            i0 = ring * segments + seg
            i1 = ring * segments + (seg + 1) % segments
            i2 = (ring + 1) * segments + (seg + 1) % segments
            i3 = (ring + 1) * segments + seg
            indices.extend([i0, i2, i1, i0, i3, i2])
    return Mesh(vertices, indices)


def make_cone(radius: float, height: float, segments: int = 10) -> Mesh:
    vertices: List[Vertex] = [Vertex(Vec3(0.0, height / 2.0, 0.0), Vec3(0.0, 1.0, 0.0))]
    indices: List[int] = []
    for i in range(segments):
        angle = 2.0 * math.pi * i / segments
        x, z = math.cos(angle) * radius, math.sin(angle) * radius
        vertices.append(Vertex(Vec3(x, -height / 2.0, z), Vec3(x, radius / max(0.01, height), z).normalized()))
    for i in range(segments):
        indices.extend([0, 1 + (i + 1) % segments, 1 + i])

    base_center = len(vertices)
    vertices.append(Vertex(Vec3(0.0, -height / 2.0, 0.0), Vec3(0.0, -1.0, 0.0)))
    base_start = len(vertices)
    for i in range(segments):
        angle = 2.0 * math.pi * i / segments
        vertices.append(Vertex(Vec3(math.cos(angle) * radius, -height / 2.0, math.sin(angle) * radius), Vec3(0.0, -1.0, 0.0)))
    for i in range(segments):
        indices.extend([base_center, base_start + i, base_start + (i + 1) % segments])
    return Mesh(vertices, indices)


def make_crescent(radius: float, thickness: float, depth: float = 0.04, segments: int = 14) -> Mesh:
    """3D extruded crescent horn (solid front + back + rim so visible from all isometric angles)."""
    vertices: List[Vertex] = []
    indices: List[int] = []
    hz = depth * 0.5
    offset = radius * 0.32

    outer_pts = []
    inner_pts = []
    for i in range(segments + 1):
        angle = math.pi * i / segments - math.pi / 2.0
        outer_pts.append((math.cos(angle) * radius, math.sin(angle) * radius))
        inner_pts.append((math.cos(angle) * (radius - thickness) + offset, math.sin(angle) * (radius - thickness)))

    for z_sign, nz in [(1.0, 1.0), (-1.0, -1.0)]:
        base = len(vertices)
        for ox, oy in outer_pts:
            vertices.append(Vertex(Vec3(ox, oy, z_sign * hz), Vec3(0.0, 0.0, nz)))
        for ix, iy in inner_pts:
            vertices.append(Vertex(Vec3(ix, iy, z_sign * hz), Vec3(0.0, 0.0, nz)))
        for i in range(segments):
            o0, o1 = base + i, base + i + 1
            n0, n1 = base + segments + 1 + i, base + segments + 2 + i
            if z_sign > 0:
                indices.extend([o0, o1, n0, o1, n1, n0])
            else:
                indices.extend([o0, n0, o1, o1, n0, n1])

    return Mesh(vertices, indices)


class GLBBuilder:
    def __init__(self):
        self.nodes: List[Dict] = []
        self.meshes: List[Dict] = []
        self.materials: List[Dict] = []
        self.accessors: List[Dict] = []
        self.buffer_views: List[Dict] = []
        self.buffers: List[Dict] = []
        self.buffer_data = bytearray()
        # Maps node_index -> {material_index: merged Mesh}
        self._node_parts: Dict[int, Dict[int, Mesh]] = {}

    def add_material(
        self,
        name: str,
        base_color: Tuple[float, float, float, float],
        metallic: float = 0.0,
        roughness: float = 0.5,
        emissive: Optional[Tuple[float, float, float]] = None,
    ) -> int:
        mat = {
            "name": name,
            "pbrMetallicRoughness": {
                "baseColorFactor": list(base_color),
                "metallicFactor": metallic,
                "roughnessFactor": roughness,
            },
        }
        if emissive:
            mat["emissiveFactor"] = list(emissive)
        self.materials.append(mat)
        return len(self.materials) - 1

    def add_node(self, name: str, translation: Optional[Tuple[float, float, float]] = None) -> int:
        node: Dict = {"name": name}
        if translation and translation != (0.0, 0.0, 0.0):
            node["translation"] = [round(v, 5) for v in translation]
        self.nodes.append(node)
        return len(self.nodes) - 1

    def attach_mesh(self, node_index: int, mesh: Mesh, material_index: int):
        """Append geometry to a bone node grouped by material so multi-part bones NEVER overwrite each other!"""
        mat_map = self._node_parts.setdefault(node_index, {})
        if material_index not in mat_map:
            mat_map[material_index] = Mesh()
        mat_map[material_index].merge(mesh)

    def _pack_primitive(self, mesh: Mesh, material_index: int) -> Dict:
        positions: List[float] = []
        normals: List[float] = []
        for v in mesh.vertices:
            positions.extend([v.position.x, v.position.y, v.position.z])
            normals.extend([v.normal.x, v.normal.y, v.normal.z])

        min_pos = [min(positions[j::3]) for j in range(3)]
        max_pos = [max(positions[j::3]) for j in range(3)]

        def add_view(raw_bytes: bytes, target: int) -> int:
            while len(self.buffer_data) % 4 != 0:
                self.buffer_data.append(0)
            off = len(self.buffer_data)
            self.buffer_data.extend(raw_bytes)
            idx = len(self.buffer_views)
            self.buffer_views.append({"buffer": 0, "byteOffset": off, "byteLength": len(raw_bytes), "target": target})
            return idx

        pos_view = add_view(struct.pack(f"<{len(positions)}f", *positions), 34962)
        norm_view = add_view(struct.pack(f"<{len(normals)}f", *normals), 34962)
        idx_view = add_view(struct.pack(f"<{len(mesh.indices)}I", *mesh.indices), 34963)

        pos_acc = len(self.accessors)
        self.accessors.append({"bufferView": pos_view, "componentType": 5126, "count": len(positions) // 3, "type": "VEC3", "min": min_pos, "max": max_pos})
        norm_acc = len(self.accessors)
        self.accessors.append({"bufferView": norm_view, "componentType": 5126, "count": len(normals) // 3, "type": "VEC3"})
        idx_acc = len(self.accessors)
        self.accessors.append({"bufferView": idx_view, "componentType": 5125, "count": len(mesh.indices), "type": "SCALAR"})

        return {
            "attributes": {"POSITION": pos_acc, "NORMAL": norm_acc},
            "indices": idx_acc,
            "material": material_index,
        }

    def build(self) -> Tuple[bytes, int]:
        total_tris = 0
        for node_idx, mat_map in self._node_parts.items():
            primitives = []
            for mat_idx, mesh in mat_map.items():
                if not mesh.indices:
                    continue
                primitives.append(self._pack_primitive(mesh, mat_idx))
                total_tris += mesh.triangle_count()
            if primitives:
                mesh_idx = len(self.meshes)
                self.meshes.append({"name": f"{self.nodes[node_idx]['name']}_Mesh", "primitives": primitives})
                self.nodes[node_idx]["mesh"] = mesh_idx

        while len(self.buffer_data) % 4 != 0:
            self.buffer_data.append(0)
        self.buffers.append({"byteLength": len(self.buffer_data)})

        gltf = {
            "asset": {"version": "2.0", "generator": "Aethervale Fantasy Creatures Generator v2.0"},
            "scene": 0,
            "scenes": [{"nodes": [0]}],
            "nodes": self.nodes,
            "meshes": self.meshes,
            "materials": self.materials,
            "accessors": self.accessors,
            "bufferViews": self.buffer_views,
            "buffers": self.buffers,
        }

        json_data = json.dumps(gltf, separators=(",", ":")).encode("utf-8")
        while len(json_data) % 4 != 0:
            json_data += b" "

        glb = bytearray()
        total_length = 12 + 8 + len(json_data) + 8 + len(self.buffer_data)
        glb.extend(struct.pack("<III", 0x46546C67, 2, total_length))
        glb.extend(struct.pack("<II", len(json_data), 0x4E4F534A))
        glb.extend(json_data)
        glb.extend(struct.pack("<II", len(self.buffer_data), 0x004E4942))
        glb.extend(self.buffer_data)
        return bytes(glb), total_tris


def _setup_standard_creature_rig(
    builder: GLBBuilder,
    body_y: float,
    neck_pos: Tuple[float, float, float],
    head_pos: Tuple[float, float, float],
    tail_pos: Tuple[float, float, float],
    tail_tip_pos: Tuple[float, float, float],
    leg_x: float,
    leg_y: float,
    leg_z: float,
    lower_y: float,
    wing_x: float,
    wing_y: float,
    wing_tip_x: float,
) -> Dict[str, int]:
    root = builder.add_node("Root", (0.0, 0.0, 0.0))
    body = builder.add_node("Body", (0.0, body_y, 0.0))
    neck = builder.add_node("Neck", neck_pos)
    head = builder.add_node("Head", head_pos)
    tail = builder.add_node("Tail", tail_pos)
    tail_tip = builder.add_node("TailTip", tail_tip_pos)

    fl_leg = builder.add_node("FrontLeftLeg", (leg_x, leg_y, leg_z))
    fl_lower = builder.add_node("FrontLeftLowerLeg", (0.0, lower_y, 0.0))
    fr_leg = builder.add_node("FrontRightLeg", (-leg_x, leg_y, leg_z))
    fr_lower = builder.add_node("FrontRightLowerLeg", (0.0, lower_y, 0.0))
    bl_leg = builder.add_node("BackLeftLeg", (leg_x, leg_y, -leg_z))
    bl_lower = builder.add_node("BackLeftLowerLeg", (0.0, lower_y, 0.0))
    br_leg = builder.add_node("BackRightLeg", (-leg_x, leg_y, -leg_z))
    br_lower = builder.add_node("BackRightLowerLeg", (0.0, lower_y, 0.0))

    l_wing = builder.add_node("LeftWing", (wing_x, wing_y, 0.0))
    l_wing_tip = builder.add_node("LeftWingTip", (wing_tip_x, 0.0, 0.0))
    r_wing = builder.add_node("RightWing", (-wing_x, wing_y, 0.0))
    r_wing_tip = builder.add_node("RightWingTip", (-wing_tip_x, 0.0, 0.0))

    builder.nodes[root]["children"] = [body]
    builder.nodes[body]["children"] = [neck, tail, fl_leg, fr_leg, bl_leg, br_leg, l_wing, r_wing]
    builder.nodes[neck]["children"] = [head]
    builder.nodes[tail]["children"] = [tail_tip]
    builder.nodes[fl_leg]["children"] = [fl_lower]
    builder.nodes[fr_leg]["children"] = [fr_lower]
    builder.nodes[bl_leg]["children"] = [bl_lower]
    builder.nodes[br_leg]["children"] = [br_lower]
    builder.nodes[l_wing]["children"] = [l_wing_tip]
    builder.nodes[r_wing]["children"] = [r_wing_tip]

    return {
        "root": root, "body": body, "neck": neck, "head": head,
        "tail": tail, "tail_tip": tail_tip,
        "fl_leg": fl_leg, "fl_lower": fl_lower, "fr_leg": fr_leg, "fr_lower": fr_lower,
        "bl_leg": bl_leg, "bl_lower": bl_lower, "br_leg": br_leg, "br_lower": br_lower,
        "l_wing": l_wing, "l_wing_tip": l_wing_tip, "r_wing": r_wing, "r_wing_tip": r_wing_tip,
    }


STANDARD_BONES = [
    "Root", "Body", "Neck", "Head", "Tail", "TailTip",
    "FrontLeftLeg", "FrontLeftLowerLeg", "FrontRightLeg", "FrontRightLowerLeg",
    "BackLeftLeg", "BackLeftLowerLeg", "BackRightLeg", "BackRightLowerLeg",
    "LeftWing", "LeftWingTip", "RightWing", "RightWingTip",
]


def generate_feather_gryphon() -> Tuple[bytes, Dict]:
    b = GLBBuilder()
    mat_body = b.add_material("GryphonBody", (0.85, 0.65, 0.16, 1.0), 0.1, 0.55)
    mat_beak = b.add_material("GryphonBeak", (0.98, 0.84, 0.22, 1.0), 0.3, 0.38)
    mat_wing = b.add_material("GryphonWing", (0.94, 0.78, 0.34, 1.0), 0.0, 0.65)
    mat_leg = b.add_material("GryphonLeg", (0.72, 0.50, 0.14, 1.0), 0.1, 0.65)
    mat_eye = b.add_material("GryphonEyes", (0.14, 0.10, 0.08, 1.0), 0.2, 0.25)

    r = _setup_standard_creature_rig(
        b, body_y=0.72, neck_pos=(0.0, 0.26, 0.32), head_pos=(0.0, 0.24, 0.16),
        tail_pos=(0.0, 0.04, -0.46), tail_tip_pos=(0.0, 0.0, -0.32),
        leg_x=0.22, leg_y=-0.22, leg_z=0.28, lower_y=-0.30,
        wing_x=0.30, wing_y=0.18, wing_tip_x=0.44,
    )

    body_m = make_sphere(0.36, 14, 10)
    body_m.transform(Mat4.scale(0.85, 0.78, 1.38))
    b.attach_mesh(r["body"], body_m, mat_body)

    chest_ruff = make_sphere(0.28, 12, 8)
    chest_ruff.transform(Mat4.translation(0.0, 0.08, 0.30) * Mat4.scale(1.0, 0.95, 0.85))
    b.attach_mesh(r["body"], chest_ruff, mat_wing)

    neck_m = make_cylinder(0.13, 0.36, 12)
    b.attach_mesh(r["neck"], neck_m, mat_body)

    head_m = make_sphere(0.18, 12, 8)
    head_m.transform(Mat4.scale(0.92, 0.90, 1.15))
    b.attach_mesh(r["head"], head_m, mat_body)

    beak_m = make_cone(0.085, 0.26, 10)
    beak_m.transform(Mat4.translation(0.0, -0.02, 0.24) * Mat4.rotation_x(math.pi / 2.0))
    b.attach_mesh(r["head"], beak_m, mat_beak)

    for s in (1, -1):
        eye_m = make_sphere(0.036, 8, 6)
        eye_m.transform(Mat4.translation(s * 0.12, 0.04, 0.11))
        b.attach_mesh(r["head"], eye_m, mat_eye)

    for i in range(3):
        crest_m = make_cone(0.036, 0.18, 8)
        crest_m.transform(Mat4.translation((i - 1) * 0.05, 0.16, -0.08) * Mat4.rotation_x(-0.45))
        b.attach_mesh(r["head"], crest_m, mat_wing)

    tail_m = make_cylinder(0.075, 0.34, 10)
    tail_m.transform(Mat4.translation(0.0, 0.0, -0.14) * Mat4.rotation_x(math.pi / 2.0))
    b.attach_mesh(r["tail"], tail_m, mat_body)

    tuft_m = make_sphere(0.11, 10, 8)
    tuft_m.transform(Mat4.scale(0.85, 0.55, 1.35))
    b.attach_mesh(r["tail_tip"], tuft_m, mat_wing)

    for upper, lower in [(r["fl_leg"], r["fl_lower"]), (r["fr_leg"], r["fr_lower"]), (r["bl_leg"], r["bl_lower"]), (r["br_leg"], r["br_lower"])]:
        um = make_cylinder(0.075, 0.32, 10)
        um.transform(Mat4.translation(0.0, -0.14, 0.0))
        b.attach_mesh(upper, um, mat_leg)
        lm = make_cylinder(0.055, 0.26, 10)
        lm.transform(Mat4.translation(0.0, -0.08, 0.0))
        b.attach_mesh(lower, lm, mat_leg)
        paw = make_sphere(0.075, 8, 6)
        paw.transform(Mat4.translation(0.0, -0.17, 0.04) * Mat4.scale(1.0, 0.55, 1.25))
        b.attach_mesh(lower, paw, mat_beak)

    for wing, tip, s in [(r["l_wing"], r["l_wing_tip"], 1.0), (r["r_wing"], r["r_wing_tip"], -1.0)]:
        wm = make_box(0.46, 0.055, 0.44)
        wm.transform(Mat4.translation(s * 0.22, 0.0, -0.04))
        b.attach_mesh(wing, wm, mat_wing)
        for f in range(3):
            feather = make_box(0.38, 0.035, 0.12)
            feather.transform(Mat4.translation(s * 0.18, -0.01, -0.16 + f * 0.14))
            b.attach_mesh(tip, feather, mat_beak if f == 0 else mat_wing)

    glb_data, total_tris = b.build()
    manifest = {
        "name": "Feather-Gryphon",
        "file": "creature_feather_gryphon.glb",
        "dimensions": {"length": 1.15, "height": 1.18, "width": 1.35},
        "triangle_count": total_tris,
        "materials": ["GryphonBody", "GryphonBeak", "GryphonWing", "GryphonLeg", "GryphonEyes"],
        "bones": STANDARD_BONES,
    }
    return glb_data, manifest


def generate_mooncalf() -> Tuple[bytes, Dict]:
    b = GLBBuilder()
    mat_body = b.add_material("MooncalfBody", (0.76, 0.86, 0.96, 1.0), 0.15, 0.48)
    mat_eyes = b.add_material("MooncalfEyes", (0.92, 0.96, 1.0, 1.0), 0.0, 0.25, (0.45, 0.72, 1.0))
    mat_horn = b.add_material("MooncalfHorn", (0.86, 0.92, 1.0, 1.0), 0.25, 0.35, (0.38, 0.62, 0.95))
    mat_leg = b.add_material("MooncalfLeg", (0.68, 0.78, 0.90, 1.0), 0.15, 0.55)

    r = _setup_standard_creature_rig(
        b, body_y=0.72, neck_pos=(0.0, 0.30, 0.18), head_pos=(0.0, 0.28, 0.12),
        tail_pos=(0.0, 0.02, -0.36), tail_tip_pos=(0.0, 0.0, -0.26),
        leg_x=0.19, leg_y=-0.22, leg_z=0.22, lower_y=-0.30,
        wing_x=0.28, wing_y=0.18, wing_tip_x=0.26,
    )

    body_m = make_sphere(0.32, 14, 10)
    body_m.transform(Mat4.scale(0.88, 0.92, 1.20))
    b.attach_mesh(r["body"], body_m, mat_body)

    neck_m = make_cylinder(0.11, 0.38, 12)
    b.attach_mesh(r["neck"], neck_m, mat_body)
    for i in range(3):
        mane = make_sphere(0.08, 8, 6)
        mane.transform(Mat4.translation(0.0, 0.10 - i * 0.09, -0.10))
        b.attach_mesh(r["neck"], mane, mat_horn)

    head_m = make_sphere(0.19, 14, 10)
    head_m.transform(Mat4.scale(1.0, 0.94, 1.08))
    b.attach_mesh(r["head"], head_m, mat_body)

    for s in (1, -1):
        eye_m = make_sphere(0.055, 10, 8)
        eye_m.transform(Mat4.translation(s * 0.10, 0.04, 0.15))
        b.attach_mesh(r["head"], eye_m, mat_eyes)

        ear_m = make_cone(0.045, 0.26, 8)
        ear_m.transform(Mat4.translation(s * 0.14, 0.18, -0.02) * Mat4.rotation_z(-s * 0.35))
        b.attach_mesh(r["head"], ear_m, mat_body)

    horn_m = make_crescent(0.13, 0.042, 0.038, 14)
    horn_m.transform(Mat4.translation(0.0, 0.24, 0.06) * Mat4.rotation_x(-0.25))
    b.attach_mesh(r["head"], horn_m, mat_horn)

    tail_m = make_cylinder(0.055, 0.26, 10)
    tail_m.transform(Mat4.translation(0.0, 0.0, -0.12) * Mat4.rotation_x(math.pi / 2.0))
    b.attach_mesh(r["tail"], tail_m, mat_body)

    orb_m = make_sphere(0.085, 10, 8)
    b.attach_mesh(r["tail_tip"], orb_m, mat_eyes)

    for upper, lower in [(r["fl_leg"], r["fl_lower"]), (r["fr_leg"], r["fr_lower"]), (r["bl_leg"], r["bl_lower"]), (r["br_leg"], r["br_lower"])]:
        um = make_cylinder(0.06, 0.32, 10)
        um.transform(Mat4.translation(0.0, -0.14, 0.0))
        b.attach_mesh(upper, um, mat_leg)
        lm = make_cylinder(0.048, 0.26, 10)
        lm.transform(Mat4.translation(0.0, -0.08, 0.0))
        b.attach_mesh(lower, lm, mat_leg)
        hoof = make_sphere(0.062, 8, 6)
        hoof.transform(Mat4.translation(0.0, -0.17, 0.02) * Mat4.scale(1.0, 0.55, 1.1))
        b.attach_mesh(lower, hoof, mat_horn)

    glb_data, total_tris = b.build()
    manifest = {
        "name": "Mooncalf",
        "file": "creature_mooncalf.glb",
        "dimensions": {"length": 1.05, "height": 1.32, "width": 0.72},
        "triangle_count": total_tris,
        "materials": ["MooncalfBody", "MooncalfEyes", "MooncalfHorn", "MooncalfLeg"],
        "emissive_parts": ["Eyes", "Horn", "TailOrb"],
        "bones": STANDARD_BONES,
    }
    return glb_data, manifest


def generate_sylvan_stag() -> Tuple[bytes, Dict]:
    b = GLBBuilder()
    mat_body = b.add_material("StagBody", (0.95, 0.92, 0.85, 1.0), 0.0, 0.65)
    mat_antler = b.add_material("StagAntler", (0.28, 0.84, 0.56, 1.0), 0.15, 0.40, (0.18, 0.58, 0.42))
    mat_mantle = b.add_material("StagMantle", (0.36, 0.72, 0.30, 1.0), 0.0, 0.75)
    mat_leg = b.add_material("StagLeg", (0.88, 0.84, 0.76, 1.0), 0.0, 0.65)

    r = _setup_standard_creature_rig(
        b, body_y=0.96, neck_pos=(0.0, 0.36, 0.32), head_pos=(0.0, 0.34, 0.14),
        tail_pos=(0.0, 0.08, -0.54), tail_tip_pos=(0.0, 0.0, -0.22),
        leg_x=0.22, leg_y=-0.32, leg_z=0.38, lower_y=-0.38,
        wing_x=0.32, wing_y=0.24, wing_tip_x=0.28,
    )

    body_m = make_sphere(0.36, 14, 10)
    body_m.transform(Mat4.scale(0.84, 0.82, 1.58))
    b.attach_mesh(r["body"], body_m, mat_body)

    for i in range(5):
        mantle = make_sphere(0.11, 10, 6)
        mantle.transform(Mat4.translation((i - 2) * 0.08, 0.24, 0.24 - i * 0.08))
        b.attach_mesh(r["body"], mantle, mat_mantle)

    neck_m = make_cylinder(0.12, 0.48, 12)
    neck_m.transform(Mat4.rotation_x(0.18))
    b.attach_mesh(r["neck"], neck_m, mat_body)

    head_m = make_sphere(0.16, 12, 8)
    head_m.transform(Mat4.scale(0.86, 0.90, 1.38))
    b.attach_mesh(r["head"], head_m, mat_body)

    # Asymmetrical glowing emerald antlers
    for i in range(3):
        ant_l = make_cylinder(0.028, 0.32, 8)
        ant_l.transform(Mat4.translation(0.14 + i * 0.06, 0.22 + i * 0.14, -0.04 * i) * Mat4.rotation_z(-0.42 - i * 0.14))
        b.attach_mesh(r["head"], ant_l, mat_antler)
    for i in range(2):
        ant_r = make_cylinder(0.025, 0.26, 8)
        ant_r.transform(Mat4.translation(-0.14 - i * 0.05, 0.20 + i * 0.12, -0.04 * i) * Mat4.rotation_z(0.36 + i * 0.14))
        b.attach_mesh(r["head"], ant_r, mat_antler)

    tail_m = make_cylinder(0.05, 0.22, 8)
    tail_m.transform(Mat4.translation(0.0, 0.0, -0.10) * Mat4.rotation_x(math.pi / 2.0))
    b.attach_mesh(r["tail"], tail_m, mat_body)
    tip_m = make_sphere(0.075, 8, 6)
    tip_m.transform(Mat4.scale(0.9, 0.5, 1.5))
    b.attach_mesh(r["tail_tip"], tip_m, mat_mantle)

    for upper, lower in [(r["fl_leg"], r["fl_lower"]), (r["fr_leg"], r["fr_lower"]), (r["bl_leg"], r["bl_lower"]), (r["br_leg"], r["br_lower"])]:
        um = make_cylinder(0.068, 0.42, 10)
        um.transform(Mat4.translation(0.0, -0.18, 0.0))
        b.attach_mesh(upper, um, mat_leg)
        lm = make_cylinder(0.048, 0.36, 10)
        lm.transform(Mat4.translation(0.0, -0.10, 0.0))
        b.attach_mesh(lower, lm, mat_leg)
        hoof = make_cylinder(0.055, 0.08, 8)
        hoof.transform(Mat4.translation(0.0, -0.24, 0.0))
        b.attach_mesh(lower, hoof, mat_antler)

    glb_data, total_tris = b.build()
    manifest = {
        "name": "Sylvan Spirit-Stag",
        "file": "creature_sylvan_stag.glb",
        "dimensions": {"length": 1.38, "height": 1.82, "width": 0.90},
        "triangle_count": total_tris,
        "materials": ["StagBody", "StagAntler", "StagMantle", "StagLeg"],
        "emissive_parts": ["Antlers"],
        "bones": STANDARD_BONES,
    }
    return glb_data, manifest


def generate_aether_tortoise() -> Tuple[bytes, Dict]:
    b = GLBBuilder()
    mat_shell = b.add_material("TortoiseShell", (0.44, 0.40, 0.34, 1.0), 0.1, 0.78)
    mat_runes = b.add_material("TortoiseRunes", (0.42, 0.72, 0.94, 1.0), 0.2, 0.55, (0.24, 0.58, 0.90))
    mat_crystal = b.add_material("TortoiseCrystal", (0.64, 0.52, 0.88, 1.0), 0.3, 0.35, (0.42, 0.30, 0.78))
    mat_body = b.add_material("TortoiseBody", (0.46, 0.54, 0.42, 1.0), 0.0, 0.76)
    mat_mushroom = b.add_material("TortoiseMushroom", (0.72, 0.86, 0.68, 1.0), 0.0, 0.62, (0.20, 0.48, 0.36))

    r = _setup_standard_creature_rig(
        b, body_y=0.46, neck_pos=(0.0, 0.04, 0.56), head_pos=(0.0, 0.12, 0.22),
        tail_pos=(0.0, -0.04, -0.56), tail_tip_pos=(0.0, 0.0, -0.16),
        leg_x=0.44, leg_y=-0.16, leg_z=0.36, lower_y=-0.18,
        wing_x=0.52, wing_y=0.28, wing_tip_x=0.25,
    )

    shell_m = make_sphere(0.56, 16, 10)
    for v in shell_m.vertices:
        if v.position.y < 0.0:
            v.position.y = 0.0
    shell_m.transform(Mat4.scale(1.18, 0.84, 1.38))
    b.attach_mesh(r["body"], shell_m, mat_shell)

    under_body = make_sphere(0.46, 12, 8)
    under_body.transform(Mat4.translation(0.0, -0.06, 0.0) * Mat4.scale(1.06, 0.38, 1.24))
    b.attach_mesh(r["body"], under_body, mat_body)

    for i in range(6):
        ang = 2.0 * math.pi * i / 6.0
        rune = make_box(0.14, 0.035, 0.14)
        rune.transform(Mat4.translation(math.cos(ang) * 0.42, 0.34, math.sin(ang) * 0.50) * Mat4.rotation_y(ang))
        b.attach_mesh(r["body"], rune, mat_runes)

    for i in range(4):
        ang = 2.0 * math.pi * i / 4.0 + math.pi / 4.0
        cryst = make_cone(0.075, 0.26, 6)
        cryst.transform(Mat4.translation(math.cos(ang) * 0.26, 0.48, math.sin(ang) * 0.32) * Mat4.rotation_z(0.18 * (1 if i % 2 == 0 else -1)))
        b.attach_mesh(r["body"], cryst, mat_crystal)

    for i in range(3):
        ang = 2.0 * math.pi * i / 3.0
        mx, mz = math.cos(ang) * 0.20, math.sin(ang) * 0.24
        stem = make_cylinder(0.028, 0.12, 8)
        stem.transform(Mat4.translation(mx, 0.44, mz))
        b.attach_mesh(r["body"], stem, mat_body)
        cap = make_sphere(0.072, 10, 6)
        cap.transform(Mat4.translation(mx, 0.51, mz) * Mat4.scale(1.1, 0.65, 1.1))
        b.attach_mesh(r["body"], cap, mat_mushroom)

    neck_m = make_cylinder(0.13, 0.24, 10)
    neck_m.transform(Mat4.rotation_x(math.pi / 3.0))
    b.attach_mesh(r["neck"], neck_m, mat_body)

    head_m = make_sphere(0.16, 12, 8)
    head_m.transform(Mat4.scale(1.05, 0.85, 1.25))
    b.attach_mesh(r["head"], head_m, mat_body)
    for i in range(3):
        beard = make_cone(0.036, 0.14, 6)
        beard.transform(Mat4.translation((i - 1) * 0.06, -0.12, 0.08) * Mat4.rotation_x(math.pi))
        b.attach_mesh(r["head"], beard, mat_mushroom)

    tail_m = make_cone(0.075, 0.20, 8)
    tail_m.transform(Mat4.rotation_x(-math.pi / 2.0))
    b.attach_mesh(r["tail"], tail_m, mat_body)
    tip_m = make_sphere(0.055, 8, 6)
    b.attach_mesh(r["tail_tip"], tip_m, mat_body)

    for upper, lower in [(r["fl_leg"], r["fl_lower"]), (r["fr_leg"], r["fr_lower"]), (r["bl_leg"], r["bl_lower"]), (r["br_leg"], r["br_lower"])]:
        um = make_cylinder(0.11, 0.22, 10)
        um.transform(Mat4.translation(0.0, -0.09, 0.0))
        b.attach_mesh(upper, um, mat_body)
        lm = make_cylinder(0.095, 0.16, 10)
        lm.transform(Mat4.translation(0.0, -0.05, 0.0))
        b.attach_mesh(lower, lm, mat_shell)

    glb_data, total_tris = b.build()
    manifest = {
        "name": "Runic Mossback Tortoise",
        "file": "creature_aether_tortoise.glb",
        "dimensions": {"length": 1.38, "height": 0.98, "width": 1.22},
        "triangle_count": total_tris,
        "materials": ["TortoiseShell", "TortoiseRunes", "TortoiseCrystal", "TortoiseBody", "TortoiseMushroom"],
        "emissive_parts": ["Runes", "Crystals", "Mushrooms"],
        "bones": STANDARD_BONES,
    }
    return glb_data, manifest


def verify(glb_path: str, manifest: Dict) -> bool:
    with open(glb_path, "rb") as f:
        data = f.read()
    magic, version, length = struct.unpack("<III", data[:12])
    assert magic == 0x46546C67 and version == 2 and length == len(data)
    json_len, json_type = struct.unpack("<II", data[12:20])
    assert json_type == 0x4E4F534A
    gltf = json.loads(data[20 : 20 + json_len].decode("utf-8").strip())

    nodes = gltf["nodes"]
    node_names = {n["name"]: i for i, n in enumerate(nodes)}
    for req in STANDARD_BONES:
        assert req in node_names, f"Missing bone: {req}"

    total_tris = 0
    for mesh in gltf["meshes"]:
        for prim in mesh["primitives"]:
            total_tris += gltf["accessors"][prim["indices"]]["count"] // 3

    assert total_tris >= 1200, f"Low triangle count: {total_tris}"
    print(f"  [PASS] {os.path.basename(glb_path)} | {total_tris} tris | {len(gltf['meshes'])} mesh nodes | {len(gltf['materials'])} mats")
    return True


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--outdir", default=".")
    args = ap.parse_args()

    rel_dir = "Assets/Art/Creatures/FantasyCreatures"
    output_dir = os.path.join(args.outdir, rel_dir)
    os.makedirs(output_dir, exist_ok=True)

    creatures = [
        ("Feather-Gryphon", generate_feather_gryphon),
        ("Mooncalf", generate_mooncalf),
        ("Sylvan Spirit-Stag", generate_sylvan_stag),
        ("Runic Mossback Tortoise", generate_aether_tortoise),
    ]

    for name, gen in creatures:
        glb_data, manifest = gen()
        glb_path = os.path.join(output_dir, manifest["file"])
        with open(glb_path, "wb") as f:
            f.write(glb_data)
        man_path = os.path.join(output_dir, manifest["file"].replace(".glb", "_manifest.json"))
        with open(man_path, "w", encoding="utf-8") as f:
            json.dump(manifest, f, indent=2)
        verify(glb_path, manifest)


if __name__ == "__main__":
    main()
