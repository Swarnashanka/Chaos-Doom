"""Builds the advanced Riftyard arena blockout (Blender -> FBX for Unity).

The arena is a floating octagonal scrap rig moored over a drowned city:
a sunken compactor pit under a central magnet-crane tower, an inner hub
ring, four cardinal spoke lanes, a circular outer ring lane and four outer
sector decks (North Tram Station, South Freight Dock, West Scrapyard,
East Maintenance Yard).  An upper catwalk wheel (service hub, four spoke
bridges and four outer catwalk spans) sits above the main level.

Coordinate convention inside this script is Unity's: +X east, +Y up,
+Z north.  Vertices are converted to Blender's Z-up frame only when the
mesh is created, matching the shipped FBX axis conversion (Blender
(x, y, z) -> Unity (x, z, y)).

Collision is data-driven from object names (see MatchBootstrap.BuildWorldGrid):
    RF_SolidColumn_*  visible mesh raised into the heightfield
    RF_Container_*    visible container body raised into the heightfield
    RF_SolidBox_*     visible mesh registered as a 3D solid box
Everything else prefixed RF_ is visual-only (or overlaps the painted
terrain / existing colliders: ramps, deck inlays, rails on diagonal edges,
distant ruins and the skyline).

Usage:
    blender -b --python game/ArtSource/maps/riftyard_blockout_build.py
    blender -b --python game/ArtSource/maps/riftyard_uv_export.py -- \\
        game/Assets/_Project/Resources/Riftyard_Blockout.fbx \\
        --from-fbx game/Assets/_Project/Resources/Riftyard_Blockout.fbx

The script writes:
    game/ArtSource/Riftyard_Blockout.blend
and (with --export, the default) the FBX and a layout JSON used by tests
and the debug-map tool.
"""

import json
import math
import os
import random
import sys

import bpy
import bmesh
from mathutils import Vector

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT_BLEND = os.path.join(ROOT, "ArtSource", "Riftyard_Blockout.blend")
OUT_FBX = os.path.join(ROOT, "Assets", "_Project", "Resources", "Riftyard_Blockout.fbx")
OUT_LAYOUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "riftyard_layout.json")

# ---------------------------------------------------------------------------
# Arena dimensions shared with MatchBootstrap / MatchRoster / tests
# ---------------------------------------------------------------------------

ARENA_HALF = 35.0            # apothem of the outer octagon (arena is +-35)
CORNER_CUT = 20.5            # diagonal chamfer; regular octagon with apothem 35
PIT_APOTHEM = 9.0
PIT_FLOOR_Y = -4.7
RAMP_INNER_X = 2.4
RAMP_OUTER_X = 9.0
RAMP_HALF_WIDTH = 2.6
RING_LANE_INNER = 24.4
RING_LANE_OUTER = 27.9
FFA_RADIUS = 25.5
WATER_TOP_Y = -8.75
WATER_BOTTOM_Y = -9.25
BOUND_X = 85.0
BOUND_Z = 75.0
CATWALK_Y = 8.2
CATWALK_SPAN_Z = 26.0

TEAM_SPAWN_X = 27.0
TEAM_SPAWN_Z = (-9.0, -3.0, 3.0, 9.0)
PICKUPS = {
    "health": [(-9.8, 0.0, 9.8), (9.8, 0.0, -9.8)],
    "ammo": [(-9.8, 0.0, -9.8), (9.8, 0.0, 9.8)],
    "fuel": [(0.0, 0.0, 20.5), (0.0, 0.0, -20.5)],
}

MAT_COLORS = {
    "RF_Deck": ((0.30, 0.33, 0.37), 0.1, 0.62, 0.0),
    "RF_DeckDark": ((0.14, 0.17, 0.20), 0.1, 0.55, 0.0),
    "RF_Steel": ((0.37, 0.41, 0.46), 0.65, 0.42, 0.0),
    "RF_Rust": ((0.43, 0.24, 0.12), 0.25, 0.62, 0.0),
    "RF_ContainerOrange": ((0.86, 0.42, 0.12), 0.45, 0.42, 0.0),
    "RF_ContainerRed": ((0.72, 0.22, 0.13), 0.45, 0.42, 0.0),
    "RF_ContainerTeal": ((0.10, 0.52, 0.53), 0.45, 0.42, 0.0),
    "RF_ContainerYellow": ((0.88, 0.66, 0.16), 0.45, 0.42, 0.0),
    "RF_CraneYellow": ((0.92, 0.63, 0.10), 0.55, 0.40, 0.0),
    "RF_Hazard": ((0.94, 0.42, 0.08), 0.35, 0.48, 0.35),
    "RF_RiftCyan": ((0.28, 0.88, 1.0), 0.0, 0.4, 3.0),
    "RF_PitRed": ((1.0, 0.25, 0.05), 0.0, 0.45, 3.2),
    "RF_Label": ((0.88, 0.93, 0.97), 0.0, 0.5, 0.0),
    "RF_VoidWater": ((0.025, 0.065, 0.10), 0.0, 0.15, 0.0),
}

MATERIALS = {}
COLLIDERS = []
TEXT_LABELS = []


# ---------------------------------------------------------------------------
# Materials + low-level mesh building
# ---------------------------------------------------------------------------

def make_materials():
    for name, (rgb, metallic, rough, emission) in MAT_COLORS.items():
        mat = bpy.data.materials.new(name)
        mat.use_nodes = True
        mat.diffuse_color = (rgb[0], rgb[1], rgb[2], 1.0)
        bsdf = mat.node_tree.nodes.get("Principled BSDF")
        if bsdf is not None:
            bsdf.inputs["Base Color"].default_value = (rgb[0], rgb[1], rgb[2], 1.0)
            bsdf.inputs["Metallic"].default_value = metallic
            bsdf.inputs["Roughness"].default_value = rough
            if emission > 0.0 and "Emission Color" in bsdf.inputs:
                bsdf.inputs["Emission Color"].default_value = (rgb[0], rgb[1], rgb[2], 1.0)
                bsdf.inputs["Emission Strength"].default_value = emission
        MATERIALS[name] = mat


def to_bl(p):
    """Unity (x, y-up, z-north) -> Blender (x, y-depth, z-up)."""
    return (p[0], p[2], p[1])


def from_bl(v):
    """Blender (x, y-depth, z-up) -> Unity (x, y-up, z-north)."""
    return (v[0], v[2], v[1])


def add_mesh(name, verts_unity, faces, mat, recalc=True):
    """Creates a mesh object from vertices expressed in Unity coordinates."""
    if name in bpy.data.objects:
        raise RuntimeError("Duplicate object name: " + name)
    mesh = bpy.data.meshes.new(name + "_mesh")
    mesh.from_pydata([to_bl(v) for v in verts_unity], [], faces)
    mesh.validate(verbose=False)
    if recalc:
        bm = bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(mesh)
        bm.free()
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj.data.materials.append(MATERIALS[mat])
    record_collider(name, verts_unity)
    return obj


def record_collider(name, verts):
    kind = None
    if name.startswith("RF_SolidBox_"):
        kind = "box"
    elif name.startswith("RF_SolidColumn_") or name.startswith("RF_Container_"):
        kind = "column"
    if kind is None:
        return
    xs = [v[0] for v in verts]
    ys = [v[1] for v in verts]
    zs = [v[2] for v in verts]
    COLLIDERS.append({
        "name": name, "kind": kind,
        "min": [round(min(xs), 3), round(min(ys), 3), round(min(zs), 3)],
        "max": [round(max(xs), 3), round(max(ys), 3), round(max(zs), 3)],
    })


def cube_faces():
    # Vertices ordered: bottom (-x,-y,-z), (+x,-y,-z), (+x,+y,-z), (-x,+y,-z),
    # top corresponding.
    return [
        (0, 1, 2, 3), (4, 7, 6, 5),
        (0, 4, 5, 1), (1, 5, 6, 2),
        (2, 6, 7, 3), (3, 7, 4, 0),
    ]


def add_box(name, cx, cz, y0, y1, sx, sz, mat, yaw_deg=0.0):
    """Axis-aligned or yawed box in Unity coordinates (cx, cz plan centre)."""
    a = math.radians(yaw_deg)
    ca, sa = math.cos(a), math.sin(a)
    hx, hz = sx * 0.5, sz * 0.5
    verts = []
    for yy in (y0, y1):
        for (lx, lz) in ((-hx, -hz), (hx, -hz), (hx, hz), (-hx, hz)):
            verts.append((cx + lx * ca - lz * sa, yy, cz + lx * sa + lz * ca))
    return add_mesh(name, verts, cube_faces(), mat)


def add_box_pair(name, boxes, mat):
    """Single mesh object made of several disjoint axis-aligned boxes.

    Keeps the blockout renderer count stable while letting a rail mesh leave
    a clean gap (used for the inner catwalk rails around the spoke mouths).
    Each box is (cx, cz, y0, y1, sx, sz).
    """
    verts = []
    faces = []
    for (cx, cz, y0, y1, sx, sz) in boxes:
        base = len(verts)
        hx, hz = sx * 0.5, sz * 0.5
        for yy in (y0, y1):
            for (lx, lz) in ((-hx, -hz), (hx, -hz), (hx, hz), (-hx, hz)):
                verts.append((cx + lx, yy, cz + lz))
        for face in cube_faces():
            faces.append(tuple(base + i for i in face))
    return add_mesh(name, verts, faces, mat)


def add_obb(name, center, size, mat, yaw_deg=0.0, pitch_deg=0.0, roll_deg=0.0):
    """Oriented box: local X length, Y height, Z width, then pitch -> yaw -> roll."""
    cy, sy = math.cos(math.radians(yaw_deg)), math.sin(math.radians(yaw_deg))
    cp, sp = math.cos(math.radians(pitch_deg)), math.sin(math.radians(pitch_deg))
    cr, sr = math.cos(math.radians(roll_deg)), math.sin(math.radians(roll_deg))
    hx, hy, hz = size[0] * 0.5, size[1] * 0.5, size[2] * 0.5
    verts = []
    for (lx, ly, lz) in (
        (-hx, -hy, -hz), (hx, -hy, -hz), (hx, hy, -hz), (-hx, hy, -hz),
        (-hx, -hy, hz), (hx, -hy, hz), (hx, hy, hz), (-hx, hy, hz),
    ):
        # Roll about local X (length axis).
        y1 = ly * cr - lz * sr
        z1 = ly * sr + lz * cr
        x1 = lx
        # Pitch about local Z (raises +X toward +Y when pitch > 0).
        x2 = x1 * cp - y1 * sp
        y2 = x1 * sp + y1 * cp
        z2 = z1
        # Yaw about Y (+X toward +Z).
        x3 = x2 * cy - z2 * sy
        z3 = x2 * sy + z2 * cy
        verts.append((center[0] + x3, center[1] + y2, center[2] + z3))
    return add_mesh(name, verts, cube_faces(), mat)


def add_prism(name, xy, y0, y1, mat):
    """Extruded vertical prism from a CCW or CW plan polygon (Unity x, z)."""
    n = len(xy)
    verts = [(p[0], y0, p[1]) for p in xy] + [(p[0], y1, p[1]) for p in xy]
    faces = []
    faces.append(tuple(reversed(range(n))))          # bottom
    faces.append(tuple(range(n, 2 * n)))             # top
    for i in range(n):
        j = (i + 1) % n
        faces.append((i, j, j + n, i + n))
    return add_mesh(name, verts, faces, mat)


def oct_xy(apothem, cx=0.0, cz=0.0, phase_deg=22.5):
    radius = apothem / math.cos(math.radians(22.5))
    out = []
    for k in range(8):
        ang = math.radians(phase_deg + 45.0 * k)
        out.append((cx + radius * math.cos(ang), cz + radius * math.sin(ang)))
    return out


def circle_xy(radius, segments=16, cx=0.0, cz=0.0, phase_deg=0.0):
    out = []
    for k in range(segments):
        ang = math.radians(phase_deg + 360.0 * k / segments)
        out.append((cx + radius * math.cos(ang), cz + radius * math.sin(ang)))
    return out


def add_oct_prism(name, apothem, y0, y1, mat, cx=0.0, cz=0.0):
    return add_prism(name, oct_xy(apothem, cx, cz), y0, y1, mat)


def add_cylinder(name, radius, y0, y1, mat, cx=0.0, cz=0.0, segments=16):
    return add_prism(name, circle_xy(radius, segments, cx, cz), y0, y1, mat)


def add_ring(name, outer_xy, inner_xy, y0, y1, mat):
    """Closed ring prism between two matching plan polygons (outer > inner)."""
    n = len(outer_xy)
    verts = []
    for y in (y0, y1):
        verts.extend((p[0], y, p[1]) for p in outer_xy)
        verts.extend((p[0], y, p[1]) for p in inner_xy)
    # Indices: outer bottom 0..n-1, inner bottom n..2n-1,
    #          outer top 2n..3n-1, inner top 3n..4n-1.
    faces = []
    for i in range(n):
        j = (i + 1) % n
        ob_i, ob_j = i, j
        ib_i, ib_j = n + i, n + j
        ot_i, ot_j = 2 * n + i, 2 * n + j
        it_i, it_j = 3 * n + i, 3 * n + j
        faces.append((ot_i, ot_j, it_j, it_i))       # top
        faces.append((ob_i, ib_i, ib_j, ob_j))       # bottom
        faces.append((ob_i, ob_j, ot_j, ot_i))       # outer wall
        faces.append((ib_i, it_i, it_j, ib_j))       # inner wall
    return add_mesh(name, verts, faces, mat)


def add_oct_ring(name, outer_a, inner_a, y0, y1, mat):
    return add_ring(name, oct_xy(outer_a), oct_xy(inner_a), y0, y1, mat)


def add_radial_ring(name, r_in, r_out, y0, y1, mat, segments=48):
    return add_ring(name, circle_xy(r_out, segments), circle_xy(r_in, segments), y0, y1, mat)


def add_ramp(name, x_sign):
    """Sloped ramp slab inside the compactor pit (east or west)."""
    x0, x1 = RAMP_INNER_X, RAMP_OUTER_X
    if x_sign < 0:
        x0, x1 = -x1, -x0
    slope = (0.0 - PIT_FLOOR_Y) / (RAMP_OUTER_X - RAMP_INNER_X)
    hw = RAMP_HALF_WIDTH
    thick = 0.34
    top = []
    bot = []
    for xx in (x0, x1):
        yy = PIT_FLOOR_Y + (abs(xx) - RAMP_INNER_X) * slope
        for zz in (-hw, hw):
            top.append((xx, yy, zz))
            bot.append((xx, yy - thick, zz))
    # top: 0 low-left, 1 low-right, 2 high-left, 3 high-right
    verts = top + bot
    faces = [
        (0, 2, 3, 1),       # top
        (4, 5, 7, 6),       # bottom
        (0, 1, 5, 4),       # low end
        (2, 6, 7, 3),       # high end
        (0, 4, 6, 2),       # side -z
        (1, 3, 7, 5),       # side +z
    ]
    return add_mesh(name, verts, faces, "RF_Deck")


def add_sign(name, text, cx, cz, y, facing, width, height, board_mat="RF_Steel"):
    """Hanging sign board with extruded label facing S/N/E/W (cardinal)."""
    normals = {"S": (0, -1), "N": (0, 1), "E": (1, 0), "W": (-1, 0)}
    nx, nz = normals[facing]
    # Board centre sits just behind the text plane.
    bx = cx - nx * 0.16
    bz = cz - nz * 0.16
    bw = width + 0.9
    bh = height + 0.65
    bt = 0.20
    if facing in ("S", "N"):
        add_box("RF_SignBoard_" + name, bx, bz, y - bh * 0.5, y + bh * 0.5, bw, bt, board_mat)
    else:
        add_box("RF_SignBoard_" + name, bx, bz, y - bh * 0.5, y + bh * 0.5, bt, bw, board_mat)
    TEXT_LABELS.append({
        "name": name, "text": text, "cx": cx, "cz": cz, "y": y,
        "facing": facing, "width": width, "height": height,
    })


def add_label_text(name, text, cx, cz, y, facing, width, height, mat="RF_Label"):
    """Adds extruded Blender text standing vertically in Unity world space."""
    curve = bpy.data.curves.new(name + "_font", "FONT")
    curve.body = text
    curve.align_x = "CENTER"
    curve.align_y = "CENTER"
    curve.size = 1.0
    curve.extrude = 0.022
    curve.resolution_u = 2
    obj = bpy.data.objects.new(name, curve)
    bpy.context.scene.collection.objects.link(obj)
    for o in bpy.context.selected_objects:
        o.select_set(False)
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.convert(target="MESH")
    obj = bpy.context.view_layer.objects.active
    mesh = obj.data
    xs = [v.co.x for v in mesh.vertices]
    ys = [v.co.y for v in mesh.vertices]
    w = max(xs) - min(xs)
    h = max(ys) - min(ys)
    scale = min(width / max(w, 1e-4), height / max(h, 1e-4))
    mx = (max(xs) + min(xs)) * 0.5
    my = (max(ys) + min(ys)) * 0.5

    # local X -> right, local Y -> up (world +Y), local Z -> facing normal.
    if facing == "S":
        right, normal = (1.0, 0.0, 0.0), (0.0, 0.0, -1.0)
    elif facing == "N":
        right, normal = (-1.0, 0.0, 0.0), (0.0, 0.0, 1.0)
    elif facing == "E":
        right, normal = (0.0, 0.0, 1.0), (1.0, 0.0, 0.0)
    else:
        right, normal = (0.0, 0.0, -1.0), (-1.0, 0.0, 0.0)
    up = (0.0, 1.0, 0.0)
    # offset text 0.03 m in front of its nominal plane towards the viewer
    px = cx + normal[0] * 0.05
    pz = cz + normal[2] * 0.05

    verts = []
    for v in mesh.vertices:
        lx = (v.co.x - mx) * scale
        ly = (v.co.y - my) * scale
        lz = v.co.z * scale
        # Text curve local Z is extrusion along +Z; map to normal, keep front face outward.
        ux = right[0] * lx + up[0] * ly + normal[0] * lz
        uy = right[1] * lx + up[1] * ly + normal[1] * lz
        uz = right[2] * lx + up[2] * ly + normal[2] * lz
        verts.append((px + ux, y + uy, pz + uz))
    polys = [tuple(p.vertices) for p in mesh.polygons]
    bpy.data.objects.remove(obj, do_unlink=True)
    bpy.data.curves.remove(curve)
    add_mesh(name, verts, polys, mat, recalc=False)


# ---------------------------------------------------------------------------
# Arena pieces
# ---------------------------------------------------------------------------

def build_base():
    add_box("RF_Void", 0.0, 0.0, WATER_BOTTOM_Y, WATER_TOP_Y,
            BOUND_X * 2.0, BOUND_Z * 2.0, "RF_VoidWater")

    # Main deck: octagonal annulus from the compactor pit to the outer rim.
    add_oct_ring("RF_MainDeck", ARENA_HALF, PIT_APOTHEM, -0.9, 0.0, "RF_Deck")
    add_oct_ring("RF_OuterEdgeTrim", ARENA_HALF, 34.55, 0.0, 0.08, "RF_Hazard")

    # Outer hull skirt and ribs give the rig its floating industrial bulk.
    add_oct_ring("RF_Hull", ARENA_HALF, 34.25, -3.7, -0.85, "RF_Rust")
    add_oct_ring("RF_HullBand", ARENA_HALF + 0.04, 34.9, -1.15, -0.85, "RF_Steel")
    for k in range(8):
        phi = math.radians(45.0 * (k + 1))
        ux, uz = math.cos(phi), math.sin(phi)
        tx, tz = -uz, ux
        for j, off in enumerate((-12.0, -4.0, 4.0, 12.0)):
            px = ux * (ARENA_HALF + 0.06) + tx * off
            pz = uz * (ARENA_HALF + 0.06) + tz * off
            # vertical rib; yaw aligns local X with the tangent.
            add_box(f"RF_HullRib_{k}_{j}", px, pz, -3.85, -0.85, 0.42, 0.42,
                    "RF_Steel", yaw_deg=math.degrees(math.atan2(tz, tx)))
        # submerged mooring pylon at each octagon vertex, plus ring fixture
        va = math.radians(22.5 + 45.0 * k)
        vr = ARENA_HALF / math.cos(math.radians(22.5))
        vx, vz = vr * math.cos(va), vr * math.sin(va)
        add_cylinder(f"RF_MooringPylon_{k}", 1.35, -8.9, -3.5, "RF_DeckDark",
                     cx=vx, cz=vz, segments=10)
        add_cylinder(f"RF_MooringCap_{k}", 1.55, -3.9, -3.4, "RF_Hazard",
                     cx=vx, cz=vz, segments=10)
        add_box(f"RF_MooringBeacon_{k}", vx, vz, -3.4, -2.7, 0.35, 0.35, "RF_PitRed")

    # Outer corner bollards set 1.5 m radially inside the eight octagon
    # vertices (solid columns) so their raised collision cells stay fully
    # inside the playable deck instead of straddling the out-of-bounds line.
    for k in range(8):
        va = math.radians(22.5 + 45.0 * k)
        vr = ARENA_HALF / math.cos(math.radians(22.5)) - 1.5
        vx, vz = vr * math.cos(va), vr * math.sin(va)
        add_oct_prism(f"RF_SolidColumn_CornerBollard_{k}", 0.55, 0.0, 1.35,
                      "RF_Hazard", cx=vx, cz=vz)
        add_oct_prism(f"RF_CornerBollardCap_{k}", 0.65, 1.35, 1.5,
                      "RF_Steel", cx=vx, cz=vz)

    # Cardinal perimeter railings (axis-aligned so their box colliders match).
    for side, axis in (("E", "x"), ("W", "x"), ("N", "z"), ("S", "z")):
        sign = 1.0 if side in ("E", "N") else -1.0
        for i, (a, b) in enumerate(((-13.2, -4.6), (-3.8, 3.8), (4.6, 13.2))):
            if axis == "x":
                add_box(f"RF_SolidBox_OuterRail_{side}{i}", sign * (ARENA_HALF - 0.28),
                        (a + b) * 0.5, 0.0, 1.0, 0.22, (b - a), "RF_Steel")
                add_box(f"RF_OuterRailCap_{side}{i}", sign * (ARENA_HALF - 0.28),
                        (a + b) * 0.5, 1.0, 1.1, 0.30, (b - a) + 0.2, "RF_Hazard")
            else:
                add_box(f"RF_SolidBox_OuterRail_{side}{i}", (a + b) * 0.5,
                        sign * (ARENA_HALF - 0.28), 0.0, 1.0, (b - a), 0.22, "RF_Steel")
                add_box(f"RF_OuterRailCap_{side}{i}", (a + b) * 0.5,
                        sign * (ARENA_HALF - 0.28), 1.0, 1.1, (b - a) + 0.2, 0.30, "RF_Hazard")

    # Diagonal perimeter rails. Runtime collision extracts a convex prism from
    # each rail mesh so it follows the diagonal instead of using a huge AABB.
    # Two segments per side leave a gap.
    for k in range(8):
        phi = math.radians(45.0 * (k + 1))
        ux, uz = math.cos(phi), math.sin(phi)
        tx, tz = -uz, ux
        yaw = math.degrees(math.atan2(tz, tx))
        for j, off in enumerate((-8.4, 8.4)):
            px = ux * (ARENA_HALF - 0.18) + tx * off
            pz = uz * (ARENA_HALF - 0.18) + tz * off
            add_box(f"RF_DiagRail_{k}_{j}", px, pz, 0.0, 1.0, 7.4, 0.16,
                    "RF_Steel", yaw_deg=yaw)
        # skip cardinal sides? They already have colliders; the decorative
        # rails add visual density and sit just inside the solid ones.

    # ------------------------------------------------------------------
    # Compactor pit
    # ------------------------------------------------------------------
    add_oct_prism("RF_PitFloor", PIT_APOTHEM + 0.1, -5.1, PIT_FLOOR_Y, "RF_DeckDark")
    add_oct_ring("RF_PitWall", PIT_APOTHEM + 0.42, PIT_APOTHEM, -4.8, 0.0, "RF_DeckDark")
    add_oct_ring("RF_PitRim", PIT_APOTHEM + 0.55, PIT_APOTHEM - 0.12, 0.0, 0.12, "RF_Hazard")
    # Red-lit compactor bands around the pit wall.
    add_oct_ring("RF_PitGlowUpper", PIT_APOTHEM - 0.05, PIT_APOTHEM - 0.32, -1.85, -1.35, "RF_PitRed")
    add_oct_ring("RF_PitGlowLower", PIT_APOTHEM - 0.05, PIT_APOTHEM - 0.32, -4.35, -3.9, "RF_PitRed")
    # Glowing floor channels radiating out from the compactor base.
    for k in range(8):
        ang = 45.0 * k + 22.5
        cx = math.cos(math.radians(ang)) * 7.45
        cz = math.sin(math.radians(ang)) * 7.45
        add_box(f"RF_PitFloorGlow_{k}", cx, cz, PIT_FLOOR_Y, PIT_FLOOR_Y + 0.09,
                2.4, 0.22, "RF_PitRed", yaw_deg=ang)
    add_radial_ring("RF_PitGlowRing", 6.1, 6.38, PIT_FLOOR_Y, PIT_FLOOR_Y + 0.08, "RF_PitRed", 32)
    # Hydraulic press/compactor housing around the mast base (inside plinth).
    add_oct_prism("RF_CompactorPress", 2.05, PIT_FLOOR_Y, PIT_FLOOR_Y + 0.55, "RF_Steel")
    add_oct_ring("RF_CompactorPressGlow", 2.25, 2.05, PIT_FLOOR_Y + 0.55, PIT_FLOOR_Y + 0.68, "RF_PitRed")

    # Ramps (collision painted by MatchBootstrap.PaintArenaTerrain).
    add_ramp("RF_PitRamp_E", 1.0)
    add_ramp("RF_PitRamp_W", -1.0)
    slope_len = math.hypot(RAMP_OUTER_X - RAMP_INNER_X, -PIT_FLOOR_Y)
    slope_deg = math.degrees(math.atan2(-PIT_FLOOR_Y, RAMP_OUTER_X - RAMP_INNER_X))
    y_mid = (PIT_FLOOR_Y + 0.0) * 0.5
    for side, xs in (("E", 1.0), ("W", -1.0)):
        xmid = xs * (RAMP_INNER_X + RAMP_OUTER_X) * 0.5
        for zz in (-RAMP_HALF_WIDTH - 0.08, RAMP_HALF_WIDTH + 0.08):
            yaw = 0.0 if xs > 0 else 180.0
            add_obb(f"RF_PitRampRail_{side}_{'N' if zz > 0 else 'S'}",
                    (xmid, y_mid + 0.95, zz), (slope_len, 0.12, 0.12), "RF_Steel",
                    yaw_deg=yaw, pitch_deg=(slope_deg if xs < 0 else slope_deg))
            # posts down to the ramp
            for t in (-0.36, 0.36):
                px = xmid + xs * t * (RAMP_OUTER_X - RAMP_INNER_X)
                py = PIT_FLOOR_Y + (abs(px) - RAMP_INNER_X) * (-PIT_FLOOR_Y / (RAMP_OUTER_X - RAMP_INNER_X))
                add_box(f"RF_PitRampPost_{side}_{'N' if zz > 0 else 'S'}_{int((t + 0.5) * 10)}",
                        px, zz, py, py + 0.95, 0.10, 0.10, "RF_Rust")
    # Hazard strips along the ramp sides.
    for side, xs in (("E", 1.0), ("W", -1.0)):
        xmid = xs * (RAMP_INNER_X + RAMP_OUTER_X) * 0.5
        for zz in (-RAMP_HALF_WIDTH + 0.1, RAMP_HALF_WIDTH - 0.1):
            add_obb(f"RF_PitRampHazard_{side}_{'N' if zz > 0 else 'S'}",
                    (xmid, y_mid + 0.025, zz), (slope_len - 0.2, 0.05, 0.22), "RF_Hazard",
                    yaw_deg=(0.0 if xs > 0 else 180.0), pitch_deg=slope_deg)

    # ------------------------------------------------------------------
    # Main-level lane inlays: hub curb, spoke lanes, circular ring lane
    # ------------------------------------------------------------------
    add_radial_ring("RF_HubCurb", 14.75, 15.15, 0.0, 0.05, "RF_DeckDark", 48)
    add_radial_ring("RF_HubLight", 15.15, 15.27, 0.0, 0.075, "RF_RiftCyan", 48)
    add_radial_ring("RF_RingLane", RING_LANE_INNER, RING_LANE_OUTER, 0.0, 0.035, "RF_DeckDark", 64)
    add_radial_ring("RF_RingLaneEdgeIn", RING_LANE_INNER, RING_LANE_INNER + 0.22, 0.035, 0.065, "RF_Hazard", 64)
    add_radial_ring("RF_RingLaneEdgeOut", RING_LANE_OUTER - 0.22, RING_LANE_OUTER, 0.035, 0.065, "RF_Hazard", 64)
    add_radial_ring("RF_RingLaneLight", 26.05, 26.2, 0.035, 0.07, "RF_RiftCyan", 64)
    for k in range(16):
        ang = math.radians(22.5 * k + 11.25)
        rr = 26.12
        add_box(f"RF_RingLanePip_{k}", math.cos(ang) * rr, math.sin(ang) * rr,
                0.035, 0.10, 0.36, 0.36, "RF_RiftCyan", yaw_deg=math.degrees(ang) + 45.0)

    lane_half = 2.2
    for name, xs, zs, yaw in (("E", 1.0, 0.0, 0.0), ("W", -1.0, 0.0, 0.0),
                              ("N", 0.0, 1.0, 90.0), ("S", 0.0, -1.0, 90.0)):
        cx, cz = xs * 19.1, zs * 19.1
        add_box(f"RF_SpokeLane_{name}", cx, cz, 0.0, 0.03, 8.2, lane_half * 2.0, "RF_DeckDark")
        for sgn in (-1.0, 1.0):
            if yaw == 0.0:
                ex, ez = cx, cz + sgn * lane_half
                add_box(f"RF_SpokeEdge_{name}_{'N' if sgn > 0 else 'S'}", ex, ez,
                        0.03, 0.06, 8.2, 0.18, "RF_Hazard")
            else:
                ex, ez = cx + sgn * lane_half, cz
                add_box(f"RF_SpokeEdge_{name}_{'E' if sgn > 0 else 'W'}", ex, ez,
                        0.03, 0.06, 0.18, 8.2, "RF_Hazard")
            for j, rr in enumerate((17.0, 21.2)):
                if yaw == 0.0:
                    lx, lz = xs * rr, cz + sgn * (lane_half + 0.22)
                    add_box(f"RF_LaneLight_{name}_{sgn}_{j}", lx, lz, 0.0, 0.10, 1.8, 0.18, "RF_RiftCyan")
                else:
                    lx, lz = cx + sgn * (lane_half + 0.22), zs * rr
                    add_box(f"RF_LaneLight_{name}_{sgn}_{j}", lx, lz, 0.0, 0.10, 0.18, 1.8, "RF_RiftCyan")


def add_container(label, cx, cz, base_y, along_x, length, width, height, mat,
                  ribs=True, rib_mat="RF_Steel"):
    sx, sz = (length, width) if along_x else (width, length)
    add_box("RF_Container_" + label, cx, cz, base_y, base_y + height, sx, sz, mat)
    if ribs:
        count = 4
        for i in range(count):
            t = (i + 1) / (count + 1) - 0.5
            if along_x:
                rx, rz = cx + t * length, cz
                add_box(f"RF_ContainerRib_{label}_{i}", rx, rz,
                        base_y - 0.02, base_y + height + 0.02, 0.14, width + 0.10, rib_mat)
            else:
                rx, rz = cx, cz + t * length
                add_box(f"RF_ContainerRib_{label}_{i}", rx, rz,
                        base_y - 0.02, base_y + height + 0.02, width + 0.10, 0.14, rib_mat)
    return "RF_Container_" + label


def add_crate(label, cx, cz, size, height, mat="RF_Steel", base_y=0.0):
    add_box("RF_SolidColumn_" + label, cx, cz, base_y, base_y + height, size, size, mat)
    # corner trim / lid band for a bit of silhouette
    add_box("RF_CrateLid_" + label, cx, cz, base_y + height - 0.12, base_y + height + 0.02,
            size + 0.08, size + 0.08, "RF_Steel")
    add_box("RF_CrateBand_" + label, cx, cz, base_y + height * 0.45, base_y + height * 0.45 + 0.16,
            size + 0.06, size + 0.06, "RF_Hazard")


def add_barrier(label, cx, cz, along_x, length=3.2, yaw_deg=0.0):
    sx, sz = (length, 0.55) if along_x else (0.55, length)
    add_box("RF_SolidColumn_" + label, cx, cz, 0.0, 1.1, sx, sz, "RF_Hazard", yaw_deg=yaw_deg)
    add_box("RF_BarrierFoot_" + label, cx, cz, 0.0, 0.16, sx + 0.2, sz + 0.2, "RF_Steel", yaw_deg=yaw_deg)


def add_scrap_pile(label, cx, cz, seed):
    rng = random.Random(seed)
    add_box("RF_SolidColumn_" + label, cx, cz, 0.0, 1.35, 2.8, 2.8, "RF_Rust")
    add_box("RF_SolidColumn_" + label + "_Top", cx + 0.15, cz - 0.1, 1.35, 2.35, 1.9, 1.9, "RF_Steel")
    for i in range(4):
        w = rng.uniform(0.7, 1.3)
        ang = rng.uniform(0, 180)
        ox = rng.uniform(-1.0, 1.0)
        oz = rng.uniform(-1.0, 1.0)
        add_obb(f"RF_Scrap_{label}_{i}", (cx + ox, 2.3 + i * 0.12, cz + oz),
                (w, 0.45, w * 0.6), "RF_Steel" if i % 2 else "RF_Rust",
                yaw_deg=ang, roll_deg=rng.uniform(-18, 18))


def build_hub_and_spokes():
    # Low crates on the inner hub corners guard the four diagonal corridors.
    for label, sx, sz, mat in (("NE", 12.2, 12.2, "RF_ContainerYellow"),
                               ("NW", -12.2, 12.2, "RF_ContainerOrange"),
                               ("SE", 12.2, -12.2, "RF_ContainerTeal"),
                               ("SW", -12.2, -12.2, "RF_ContainerRed")):
        add_crate("HubCrate_" + label, sx, sz, 1.9, 1.7, mat)
        add_box("RF_HubCrateTop_" + label, sx, sz, 1.72, 1.78, 1.98, 1.98, "RF_Steel")
        # small cyan safety light on the pit-facing corner
        add_box("RF_HubCrateLight_" + label, sx * 0.86, sz * 0.86, 0.25, 0.55, 0.22, 0.22, "RF_RiftCyan")

    # Containers flanking each of the four spoke lanes.
    spoke_specs = (
        ("E", [(19.5, 4.6, True, "RF_ContainerOrange"), (19.5, -4.6, True, "RF_ContainerTeal")]),
        ("W", [(-19.5, 4.6, True, "RF_ContainerTeal"), (-19.5, -4.6, True, "RF_ContainerRed")]),
        ("N", [(4.6, 19.5, False, "RF_ContainerYellow"), (-4.6, 19.5, False, "RF_ContainerOrange")]),
        ("S", [(4.6, -19.5, False, "RF_ContainerRed"), (-4.6, -19.5, False, "RF_ContainerTeal")]),
    )
    for side, items in spoke_specs:
        for i, (cx, cz, along_x, mat) in enumerate(items):
            add_container(f"Spoke{side}{i}", cx, cz, 0.0, along_x, 6.0, 2.5, 2.6, mat)

    # Low barriers further out on the diagonal corridors (cover for rotations).
    add_barrier("DiagBarrier_NE", 16.8, 12.0, True, 3.0, yaw_deg=45.0)
    add_barrier("DiagBarrier_SW", -16.8, -12.0, True, 3.0, yaw_deg=45.0)
    add_barrier("DiagBarrier_NW", -16.8, 12.0, True, 3.0, yaw_deg=-45.0)
    add_barrier("DiagBarrier_SE", 16.8, -12.0, True, 3.0, yaw_deg=-45.0)


def build_world_spawns():
    # Team A (west) and Team B (east) spawn pads.
    for side, sx in (("W", -TEAM_SPAWN_X), ("E", TEAM_SPAWN_X)):
        for i, sz in enumerate(TEAM_SPAWN_Z):
            add_oct_prism(f"RF_SpawnRing_{side}{i}", 1.95, 0.0, 0.045, "RF_Hazard", cx=sx, cz=sz)
            add_oct_prism(f"RF_SpawnPad_{side}{i}", 1.55, 0.045, 0.075, "RF_RiftCyan", cx=sx, cz=sz)
            # four small directional chevrons pointing toward the arena centre
            dirx = -1.0 if sx > 0 else 1.0
            for j, off in enumerate((-0.75, 0.0, 0.75)):
                bx = sx + dirx * (1.75 + abs(off) * 0.0)
                add_box(f"RF_SpawnChevron_{side}{i}_{j}", bx, sz + off, 0.076, 0.10,
                        0.36, 0.24, "RF_RiftCyan", yaw_deg=(0.0 if dirx > 0 else 180.0))


def build_west_scrapyard():
    # Team A backdrop: stacked containers and scrap piles outside the ring lane.
    add_container("WestStack0", -32.25, 0.0, 0.0, False, 6.0, 2.5, 2.6, "RF_ContainerTeal")
    add_container("WestStack1", -32.25, 0.0, 2.6, False, 5.9, 2.45, 2.55, "RF_ContainerOrange")
    add_container("WestSideN", -32.0, 12.2, 0.0, True, 5.2, 2.4, 2.6, "RF_ContainerRed")
    add_container("WestSideS", -32.0, -12.2, 0.0, True, 5.2, 2.4, 2.6, "RF_ContainerYellow")
    add_scrap_pile("ScrapPile_WN", -31.9, 6.25, 4101)
    add_scrap_pile("ScrapPile_WS", -31.9, -6.25, 4102)

    # Small yellow scrap crane over the north scrap pile.
    add_box("RF_SolidColumn_ScrapCraneBase", -32.5, 9.1, 0.0, 6.4, 0.72, 0.72, "RF_CraneYellow")
    add_box("RF_ScrapCraneCab", -32.1, 9.1, 4.7, 6.0, 1.3, 1.5, "RF_Steel")
    add_box("RF_ScrapCraneBoom", -29.6, 9.1, 5.95, 6.35, 6.2, 0.5, "RF_CraneYellow")
    add_box("RF_ScrapCraneCable", -27.4, 9.1, 3.25, 6.0, 0.12, 0.12, "RF_Steel")
    add_obb("RF_ScrapCraneMagnet", (-27.4, 2.85, 9.1), (1.7, 0.75, 1.7), "RF_Rust",
            yaw_deg=15.0, roll_deg=4.0)
    add_box("RF_ScrapCraneBeacon", -27.4, 9.1, 2.42, 2.55, 0.3, 0.3, "RF_PitRed")
    add_box("RF_ScrapCraneBrace", -32.2, 9.1, 5.4, 5.8, 1.2, 0.36, "RF_Rust", yaw_deg=0.0)

    # Sign mounted on the outer west edge facing the arena.
    add_sign("WEST_SCRAPYARD", "WEST SCRAPYARD", -34.25, 0.0, 5.7, "E", 9.8, 1.15)


def build_east_maintenance():
    add_container("EastStack0", 32.25, 0.0, 0.0, False, 6.0, 2.5, 2.6, "RF_ContainerOrange")
    add_container("EastStack1", 32.25, 0.0, 2.6, False, 5.9, 2.45, 2.55, "RF_ContainerTeal")
    add_container("EastSideN", 32.0, 12.2, 0.0, True, 5.2, 2.4, 2.6, "RF_ContainerYellow")
    add_container("EastSideS", 32.0, -12.2, 0.0, True, 5.2, 2.4, 2.6, "RF_ContainerRed")

    # Twin treatment / coolant tanks.
    for i, cz in enumerate((6.3, -6.3)):
        add_cylinder(f"RF_SolidColumn_Tank_E{i}", 2.0, 0.0, 4.6, "RF_ContainerTeal", cx=32.0, cz=cz, segments=12)
        add_cylinder(f"RF_TankRoof_E{i}", 1.85, 4.6, 4.95, "RF_Steel", cx=32.0, cz=cz, segments=12)
        ring_xy_o = circle_xy(2.08, 12, 32.0, cz)
        ring_xy_i = circle_xy(2.0, 12, 32.0, cz)
        add_ring(f"RF_TankBand_E{i}", ring_xy_o, ring_xy_i, 2.1, 2.45, "RF_Hazard")
        add_ring(f"RF_TankLight_E{i}", ring_xy_i, circle_xy(1.92, 12, 32.0, cz), 4.15, 4.3, "RF_RiftCyan")
    # Overhead pipe bridge between the tanks above the container stack.
    add_box("RF_PipeRack_Main", 32.35, 0.0, 5.65, 6.05, 0.46, 9.4, "RF_Steel")
    add_box("RF_PipeRack_Lower", 31.72, 0.0, 5.25, 5.53, 0.30, 9.4, "RF_Rust")
    for i, cz in enumerate((6.3, -6.3)):
        add_box(f"RF_PipeRiser_E{i}", 32.35, cz, 4.95, 5.75, 0.42, 0.42, "RF_Steel")
    for cz in (-2.6, 0.0, 2.6):
        add_box("RF_PipeHanger_" + str(cz), 32.35, cz, 5.1, 5.65, 0.18, 0.18, "RF_Rust")

    # Maintenance jib crane on the south side.
    add_box("RF_SolidColumn_MaintCraneBase", 32.5, -9.25, 0.0, 6.4, 0.72, 0.72, "RF_CraneYellow")
    add_box("RF_MaintCraneCab", 32.1, -9.25, 4.75, 6.0, 1.25, 1.45, "RF_Steel")
    add_box("RF_MaintCraneBoom", 29.6, -9.25, 5.95, 6.35, 6.2, 0.5, "RF_CraneYellow")
    add_box("RF_MaintCraneCable", 27.6, -9.25, 3.8, 6.0, 0.12, 0.12, "RF_Steel")
    add_box("RF_MaintCraneHook", 27.6, -9.25, 3.2, 3.85, 0.75, 0.55, "RF_Hazard")
    add_box("RF_MaintCraneBeacon", 27.6, -9.25, 2.95, 3.2, 0.26, 0.26, "RF_PitRed")

    # Small tool crates near the maintenance jib.
    add_crate("MaintCrate_N", 31.6, 9.25, 1.35, 1.45, "RF_Steel")
    add_crate("MaintCrate_S", 30.4, -12.1, 1.35, 1.45, "RF_Rust")

    add_sign("EAST_MAINTENANCE_YARD", "EAST MAINTENANCE YARD", 34.25, 0.0, 5.7, "W", 11.8, 1.05)


def build_north_tram_station():
    # Arched canopy over the outer north sector.
    profile = []
    span_z = 5.8
    base_z = 31.8
    steps = 8
    for i in range(steps + 1):
        t = i / steps
        off = -span_z * 0.5 + span_z * t
        y = 6.0 + 1.65 * math.sin(math.pi * t)
        profile.append((off, y))
    # Back along the underside (0.22 thick) to form a closed cross-section.
    under = [(off, y - 0.22) for off, y in reversed(profile)]
    section = profile + under
    # Extrude along X from -12.2 to 12.2 (Unity coords).
    n = len(section)
    verts = []
    for xx in (-12.2, 12.2):
        for (off, yy) in section:
            verts.append((xx, yy, base_z + off))
    faces = [tuple(range(n - 1, -1, -1)), tuple(range(n, 2 * n))]
    for i in range(n):
        j = (i + 1) % n
        faces.append((i, j, j + n, i + n))
    add_mesh("RF_SolidBox_StationRoof", verts, faces, "RF_ContainerTeal")
    # Corrugated roof ribs running across the arch.
    for i, xx in enumerate((-11.0, -7.4, -3.8, -0.2, 3.4, 7.0, 10.6)):
        add_box(f"RF_StationRoofRib_{i}", xx, base_z, 6.02, 7.72, 0.22, span_z + 0.25, "RF_Steel")
    # Canopy posts (solid columns) and arched truss beams.
    for i, (xx, zz) in enumerate(((-10.0, 29.6), (-5.0, 29.6), (5.0, 29.6), (10.0, 29.6),
                                  (-10.0, 34.0), (-5.0, 34.0), (5.0, 34.0), (10.0, 34.0))):
        add_box(f"RF_SolidColumn_StationPost_{i}", xx, zz, 0.0, 6.05, 0.44, 0.44, "RF_Rust")
        add_box(f"RF_StationPostFoot_{i}", xx, zz, 0.0, 0.35, 0.7, 0.7, "RF_Steel")
    add_box("RF_StationBeam_S", 0.0, 29.6, 5.75, 6.15, 21.0, 0.32, "RF_Rust")
    add_box("RF_StationBeam_N", 0.0, 34.0, 5.75, 6.15, 21.0, 0.32, "RF_Rust")
    add_box("RF_StationHanger_C", 0.0, 31.8, 7.25, 7.62, 24.6, 0.24, "RF_Steel")

    # Tram rails and parked tram car.
    add_box("RF_TramRail_N", 0.0, 32.62, 0.0, 0.10, 24.0, 0.14, "RF_Steel")
    add_box("RF_TramRail_S", 0.0, 31.38, 0.0, 0.10, 24.0, 0.14, "RF_Steel")
    for i, xx in enumerate((-11.5, -7.5, -3.5, 0.5, 4.5, 8.5, 11.5)):
        add_box(f"RF_TramSleeper_{i}", xx, 32.0, 0.0, 0.055, 0.28, 1.75, "RF_DeckDark")

    # Tram car body (off-centre to keep the main north lane open).
    add_box("RF_SolidColumn_TramCar", -7.5, 32.0, 0.18, 2.95, 7.8, 2.45, "RF_ContainerTeal")
    add_box("RF_TramRoof", -7.5, 32.0, 2.95, 3.22, 8.0, 2.6, "RF_Steel")
    add_box("RF_TramSkirt", -7.5, 32.0, 0.18, 0.58, 8.05, 2.55, "RF_Steel")
    add_box("RF_TramWindow_S", -7.5, 30.74, 1.65, 2.55, 6.4, 0.05, "RF_RiftCyan")
    add_box("RF_TramWindow_N", -7.5, 33.26, 1.65, 2.55, 6.4, 0.05, "RF_RiftCyan")
    add_box("RF_TramHeadlight_E", -3.55, 32.0, 0.95, 1.45, 0.08, 0.7, "RF_RiftCyan")
    add_box("RF_TramHeadlight_W", -11.45, 32.0, 0.95, 1.45, 0.08, 0.7, "RF_PitRed")
    add_box("RF_TramPantograph", -7.5, 32.0, 3.22, 4.05, 0.16, 1.7, "RF_Steel")

    # Station freight container to the east of the lane.
    add_container("NorthStation", 8.4, 32.1, 0.0, True, 4.8, 2.45, 2.6, "RF_ContainerOrange")
    add_crate("NorthCrate_W", -11.7, 30.2, 1.3, 1.3, "RF_Rust")
    add_barrier("NorthBarrier_E", 3.9, 29.4, False, 2.8)

    add_sign("NORTH_TRAM_STATION", "NORTH TRAM STATION", 0.0, 28.42, 4.95, "S", 12.8, 1.15)


def build_south_freight_dock():
    # Portal gantry crane over the dock berth.
    for i, (xx, zz) in enumerate(((-11.5, -30.6), (11.5, -30.6), (-11.5, -33.7), (11.5, -33.7))):
        add_box(f"RF_SolidColumn_GantryLeg_{i}", xx, zz, 0.0, 8.1, 0.72, 0.72, "RF_CraneYellow")
        add_box(f"RF_GantryLegFoot_{i}", xx, zz, 0.0, 0.45, 1.15, 1.15, "RF_Steel")
    add_box("RF_SolidBox_GantryTop_S", 0.0, -30.6, 8.1, 8.85, 24.4, 0.72, "RF_CraneYellow")
    add_box("RF_SolidBox_GantryTop_N", 0.0, -33.7, 8.1, 8.85, 24.4, 0.72, "RF_CraneYellow")
    add_box("RF_GantryTopCross_W", -11.5, -32.15, 8.1, 8.7, 0.6, 3.8, "RF_CraneYellow")
    add_box("RF_GantryTopCross_E", 11.5, -32.15, 8.1, 8.7, 0.6, 3.8, "RF_CraneYellow")
    # Trolley + hoist cable + hanging container.
    add_box("RF_GantryTrolley", 2.2, -32.15, 7.35, 8.15, 1.9, 2.6, "RF_Steel")
    add_box("RF_GantryCable_0", 0.8, -32.15, 5.85, 7.35, 0.12, 0.12, "RF_Steel")
    add_box("RF_GantryCable_1", 3.6, -32.15, 5.85, 7.35, 0.12, 0.12, "RF_Rust")
    add_box("RF_SolidBox_DockHoist", 2.2, -32.15, 3.25, 5.85, 4.3, 2.4, "RF_ContainerRed")
    for i in range(4):
        t = (i + 1) / 5.0 - 0.5
        add_box(f"RF_DockHoistRib_{i}", 2.2 + t * 4.3, -32.15, 3.23, 5.87, 0.14, 2.5, "RF_Steel")

    # Containers stacked inside and in front of the portal.
    add_container("DockStack0", -7.2, -32.15, 0.0, True, 4.8, 2.4, 2.6, "RF_ContainerTeal")
    add_container("DockStack1", -7.2, -32.15, 2.6, True, 4.76, 2.35, 2.5, "RF_ContainerYellow")
    add_container("DockRight", 8.2, -32.15, 0.0, True, 4.8, 2.4, 2.6, "RF_ContainerOrange")
    add_container("DockFrontW", -8.3, -29.1, 0.0, True, 4.6, 2.3, 2.6, "RF_ContainerRed")
    add_container("DockFrontE", 8.3, -29.1, 0.0, True, 4.6, 2.3, 2.6, "RF_ContainerTeal")
    add_crate("DockCrate", 5.4, -27.6, 1.25, 1.3, "RF_Steel")

    # Sign gate at the dock approach (thin posts flank the central lane).
    for i, xx in enumerate((-5.6, 5.6)):
        add_box(f"RF_SolidColumn_DockSignPost_{i}", xx, -28.55, 0.0, 5.85, 0.28, 0.28, "RF_Rust")
    add_sign("SOUTH_FREIGHT_DOCK", "SOUTH FREIGHT DOCK", 0.0, -28.42, 5.05, "N", 9.9, 1.12)


def build_diagonal_corners():
    # One container per diagonal corner, alternating orientation for a
    # four-fold rotational layout along the chamfered edges.
    specs = (
        ("NE", 21.0, 23.0, False, "RF_ContainerOrange"),
        ("SE", 23.0, -21.0, True, "RF_ContainerTeal"),
        ("SW", -21.0, -23.0, False, "RF_ContainerYellow"),
        ("NW", -23.0, 21.0, True, "RF_ContainerRed"),
    )
    for label, cx, cz, along_x, mat in specs:
        add_container("Diag" + label, cx, cz, 0.0, along_x, 4.6, 2.4, 2.6, mat)
        # a small crate tucked beside each container on the outer side
        if label == "NE":
            add_crate("DiagCrate_NE", 24.4, 17.8, 1.2, 1.25, "RF_Steel")
        elif label == "SE":
            add_crate("DiagCrate_SE", 17.8, -24.4, 1.2, 1.25, "RF_Rust")
        elif label == "SW":
            add_crate("DiagCrate_SW", -24.4, -17.8, 1.2, 1.25, "RF_Steel")
        else:
            add_crate("DiagCrate_NW", -17.8, 24.4, 1.2, 1.25, "RF_Rust")


def build_crane_and_catwalks():
    # ------------------------------------------------------------------
    # Central magnet crane tower in the compactor pit
    # ------------------------------------------------------------------
    add_oct_prism("RF_SolidBox_CranePlinth", 2.25, PIT_FLOOR_Y, -2.55, "RF_Steel")
    add_oct_ring("RF_CranePlinthTrim", 2.42, 2.2, -2.85, -2.55, "RF_CraneYellow")
    add_oct_prism("RF_SolidBox_CraneMast", 1.35, -2.55, 18.2, "RF_Steel")
    # Painted hazard/yellow maintenance bands along the lower mast.
    for i, yy in enumerate((-1.0, 2.0, 5.0, 8.0, 11.0, 14.0)):
        add_oct_ring(f"RF_CraneMastBand_{i}", 1.46, 1.32, yy, yy + 0.42, "RF_CraneYellow")
    # Lattice-like corner ribs on the lower mast.
    for i in range(4):
        ang = math.radians(45.0 * i)
        px, pz = math.cos(ang) * 1.18, math.sin(ang) * 1.18
        add_box(f"RF_CraneMastRib_{i}", px, pz, -2.4, 17.8, 0.26, 0.26, "RF_CraneYellow",
                yaw_deg=45.0 * i)
    add_oct_prism("RF_SolidBox_CraneMastUpper", 0.92, 18.2, 24.8, "RF_CraneYellow")
    add_oct_ring("RF_CraneMastCollar", 1.25, 0.9, 18.05, 18.5, "RF_Rust")
    add_oct_prism("RF_CraneSpire", 0.38, 24.8, 26.9, "RF_Steel")
    add_box("RF_CraneBeacon", 0.0, 0.0, 26.9, 27.35, 0.62, 0.62, "RF_RiftCyan")
    add_oct_ring("RF_CraneSpireRing", 0.85, 0.38, 25.4, 25.72, "RF_RiftCyan")

    # Upper service wheel at y=8.2 around the mast.
    add_oct_prism("RF_SolidBox_CraneServiceDeck", 7.0, CATWALK_Y - 0.35, CATWALK_Y, "RF_Deck")
    add_oct_ring("RF_ServiceDeckEdge", 7.25, 6.96, CATWALK_Y - 0.02, CATWALK_Y + 0.08, "RF_Hazard")
    add_oct_prism("RF_SolidBox_CraneTurntable", 3.05, CATWALK_Y, CATWALK_Y + 1.15, "RF_CraneYellow")
    add_oct_ring("RF_CraneTurntableLight", 3.1, 2.82, CATWALK_Y + 1.15, CATWALK_Y + 1.28, "RF_RiftCyan")
    # Operator cab on the service deck (diagonal corner, clear of the bridges).
    add_box("RF_SolidBox_CraneCab", 4.75, 4.75, CATWALK_Y, CATWALK_Y + 2.35, 3.0, 3.0, "RF_Steel")
    add_box("RF_CraneCabWindow_S", 4.75, 3.22, CATWALK_Y + 1.1, CATWALK_Y + 1.95, 2.3, 0.08, "RF_RiftCyan")
    add_box("RF_CraneCabWindow_W", 3.22, 4.75, CATWALK_Y + 1.1, CATWALK_Y + 1.95, 0.08, 2.3, "RF_RiftCyan")
    add_box("RF_CraneCabRoof", 4.75, 4.75, CATWALK_Y + 2.35, CATWALK_Y + 2.52, 3.25, 3.25, "RF_CraneYellow")
    add_box("RF_CraneCabBeacon", 4.75, 3.25, CATWALK_Y + 2.52, CATWALK_Y + 2.85, 0.28, 0.28, "RF_PitRed")

    # Upper catwalk wheel: four spoke bridges, four outer segments and rails.
    # Spokes reach 24.6 m so they overlap the outer segments (which start at
    # 24.4 m) and close the collision gap at the wheel rim.
    width = 3.2
    half = width * 0.5
    spoke_outer = 24.6
    spoke_len = spoke_outer - 7.0
    spoke_rail_len = spoke_outer - 7.1
    spoke_glow_len = spoke_outer - 7.4
    for name, mirror in (("E", 1.0), ("W", -1.0)):
        cx = mirror * (7.0 + spoke_outer) * 0.5
        add_box(f"RF_SolidBox_CatwalkSpoke_{name}", cx, 0.0,
                CATWALK_Y - 0.35, CATWALK_Y, spoke_len, width, "RF_Steel")
        add_box(f"RF_CatwalkSpokeGlow_{name}", cx, 0.0, CATWALK_Y, CATWALK_Y + 0.05, spoke_glow_len, 0.20, "RF_RiftCyan")
        for sgn in (-1.0, 1.0):
            add_box(f"RF_SolidBox_CatwalkSpokeRail_{name}_{'N' if sgn > 0 else 'S'}",
                    cx, sgn * (half - 0.08), CATWALK_Y, CATWALK_Y + 0.95, spoke_rail_len, 0.16, "RF_Rust")
    for name, mirror in (("N", 1.0), ("S", -1.0)):
        cz = mirror * (7.0 + spoke_outer) * 0.5
        add_box(f"RF_SolidBox_CatwalkSpoke_{name}", 0.0, cz,
                CATWALK_Y - 0.35, CATWALK_Y, width, spoke_len, "RF_Steel")
        add_box(f"RF_CatwalkSpokeGlow_{name}", 0.0, cz, CATWALK_Y, CATWALK_Y + 0.05, 0.20, spoke_glow_len, "RF_RiftCyan")
        for sgn in (-1.0, 1.0):
            add_box(f"RF_SolidBox_CatwalkSpokeRail_{name}_{'E' if sgn > 0 else 'W'}",
                    sgn * (half - 0.08), cz, CATWALK_Y, CATWALK_Y + 0.95, 0.16, spoke_rail_len, "RF_Rust")

    seg_len = 30.0
    for name, cz, along_x in (("N", CATWALK_SPAN_Z, True), ("S", -CATWALK_SPAN_Z, True),
                              ("E", CATWALK_SPAN_Z, False), ("W", -CATWALK_SPAN_Z, False)):
        if along_x:
            # Outer catwalk segment runs along X, passing over the N/S spoke.
            add_box(f"RF_SolidBox_CatwalkOuter_{name}", 0.0, cz,
                    CATWALK_Y - 0.35, CATWALK_Y, seg_len, width, "RF_Steel")
            add_box(f"RF_CatwalkGlow_{name}", 0.0, cz, CATWALK_Y, CATWALK_Y + 0.05, seg_len - 0.5, 0.2, "RF_RiftCyan")
            # outer rail continuous, inner rail split around the spoke opening
            for sgn in (-1.0, 1.0):
                zz = cz + sgn * (half - 0.08)
                rail_name = f"RF_SolidBox_CatwalkRail_{name}_{'Outer' if sgn * cz > 0 else 'Inner'}"
                if sgn * cz > 0:
                    add_box(rail_name, 0.0, zz, CATWALK_Y, CATWALK_Y + 0.95,
                            seg_len, 0.16, "RF_Rust")
                else:
                    gap = 1.6
                    rail_len = seg_len * 0.5 - gap
                    rail_ctr = gap + rail_len * 0.5
                    add_box_pair(rail_name, [
                        (-rail_ctr, zz, CATWALK_Y, CATWALK_Y + 0.95, rail_len, 0.16),
                        (rail_ctr, zz, CATWALK_Y, CATWALK_Y + 0.95, rail_len, 0.16),
                    ], "RF_Rust")
            # support posts at segment ends (outside ring lane)
            for i, xx in enumerate((-13.4, 13.4)):
                add_box(f"RF_SolidColumn_CatwalkPost_{name}{i}", xx, cz, 0.0, CATWALK_Y - 0.35,
                        0.5, 0.5, "RF_Rust")
                add_box(f"RF_CatwalkPostBrace_{name}{i}", xx, cz - math.copysign(1.4, cz),
                        5.7, 6.05, 0.3, 2.6, "RF_Steel")
        else:
            add_box(f"RF_SolidBox_CatwalkOuter_{name}", cz, 0.0,
                    CATWALK_Y - 0.35, CATWALK_Y, width, seg_len, "RF_Steel")
            add_box(f"RF_CatwalkGlow_{name}", cz, 0.0, CATWALK_Y, CATWALK_Y + 0.05, 0.2, seg_len - 0.5, "RF_RiftCyan")
            for sgn in (-1.0, 1.0):
                xx = cz + sgn * (half - 0.08)
                rail_name = f"RF_SolidBox_CatwalkRail_{name}_{'Outer' if sgn * cz > 0 else 'Inner'}"
                if sgn * cz > 0:
                    add_box(rail_name, xx, 0.0, CATWALK_Y, CATWALK_Y + 0.95,
                            0.16, seg_len, "RF_Rust")
                else:
                    gap = 1.6
                    rail_len = seg_len * 0.5 - gap
                    rail_ctr = gap + rail_len * 0.5
                    add_box_pair(rail_name, [
                        (xx, -rail_ctr, CATWALK_Y, CATWALK_Y + 0.95, 0.16, rail_len),
                        (xx, rail_ctr, CATWALK_Y, CATWALK_Y + 0.95, 0.16, rail_len),
                    ], "RF_Rust")
            for i, zz in enumerate((-13.4, 13.4)):
                add_box(f"RF_SolidColumn_CatwalkPost_{name}{i}", cz, zz, 0.0, CATWALK_Y - 0.35,
                        0.5, 0.5, "RF_Rust")
                add_box(f"RF_CatwalkPostBrace_{name}{i}", cz - math.copysign(1.4, cz), zz,
                        5.7,6.05, 2.6, 0.3, "RF_Steel")
        # little hazard plates on the outer face of each catwalk
        if along_x:
            add_box(f"RF_CatwalkHazard_{name}", 7.0, cz, CATWALK_Y - 0.36, CATWALK_Y - 0.24,
                    1.6, width + 0.1, "RF_Hazard")
        else:
            add_box(f"RF_CatwalkHazard_{name}", cz, 7.0, CATWALK_Y - 0.36, CATWALK_Y - 0.24,
                    width + 0.1, 1.6, "RF_Hazard")

    # ------------------------------------------------------------------
    # Crane booms: four diagonal arms at ~16-18.5 m with hanging containers
    # ------------------------------------------------------------------
    boom_root_r = 2.4
    boom_tip_r = 20.5
    boom_len = boom_tip_r - boom_root_r
    hang_specs = (
        ("NE", 45.0, "RF_ContainerOrange", True),
        ("SE", 135.0, "RF_ContainerTeal", False),
        ("SW", 225.0, "RF_ContainerYellow", True),
        ("NW", 315.0, "RF_ContainerRed", False),
    )
    for name, deg, cmat, along_x in hang_specs:
        ang = math.radians(deg)
        ux, uz = math.cos(ang), math.sin(ang)
        # Arm rises from root y=15.4 to tip y=18.6.
        root = (ux * boom_root_r, 15.4, uz * boom_root_r)
        tip = (ux * boom_tip_r, 18.6, uz * boom_tip_r)
        mid = tuple((root[i] + tip[i]) * 0.5 for i in range(3))
        dx, dy, dz = tip[0] - root[0], tip[1] - root[1], tip[2] - root[2]
        horiz = math.hypot(dx, dz)
        pitch = math.degrees(math.atan2(dy, horiz))
        yaw = math.degrees(math.atan2(uz, ux))
        add_obb(f"RF_CraneBoom_{name}", mid, (math.hypot(horiz, dy), 0.85, 1.35),
                "RF_CraneYellow", yaw_deg=yaw, pitch_deg=pitch)
        # Parallel lower tension chord and root gusset.
        add_obb(f"RF_CraneBoomChord_{name}", (mid[0], mid[1] - 0.95, mid[2]),
                (boom_len * 0.92, 0.22, 0.26), "RF_Rust", yaw_deg=yaw, pitch_deg=pitch)
        add_box(f"RF_CraneBoomRoot_{name}", ux * 3.0, uz * 3.0, 14.6, 16.0, 1.6, 1.6, "RF_CraneYellow",
                yaw_deg=yaw)
        # Tip pulley and the trolley hoist that carries the hanging container.
        add_obb(f"RF_CraneBoomTip_{name}", (ux * 19.7, 18.55, uz * 19.7), (2.0, 1.0, 1.5),
                "RF_Steel", yaw_deg=yaw)
        hang_center_x, hang_center_z = ux * 15.2, uz * 15.2
        boom_y_at_hang = 15.4 + (15.2 - boom_root_r) / (boom_tip_r - boom_root_r) * 3.2
        # Hoist cable hangs from the boom underside to the container roof, with
        # a small trolley block where it meets the boom.
        add_box(f"RF_CraneTrolley_{name}", hang_center_x, hang_center_z,
                boom_y_at_hang - 0.62, boom_y_at_hang + 0.12, 0.95, 1.55, "RF_Steel",
                yaw_deg=yaw)
        add_box(f"RF_CraneCable_{name}", hang_center_x, hang_center_z, 12.55,
                boom_y_at_hang - 0.5, 0.13, 0.13, "RF_Steel")
        for end_sign in (-1.0, 1.0):
            off = 1.35 * end_sign
            if along_x:
                cable_x, cable_z = hang_center_x + off * math.cos(ang), hang_center_z + off * math.sin(ang)
            else:
                cable_x, cable_z = hang_center_x - off * math.sin(ang), hang_center_z + off * math.cos(ang)
            add_box(f"RF_CraneCableSling_{name}_{'A' if end_sign < 0 else 'B'}",
                    cable_x, cable_z, 12.55, boom_y_at_hang - 0.5, 0.09, 0.09, "RF_Rust")
        # Hanging container sits at y 10.0..12.6 (solid box; ribs decorative).
        if along_x:
            add_box(f"RF_SolidBox_CraneHang_{name}", hang_center_x, hang_center_z,
                    10.0, 12.6, 4.3, 2.4, cmat)
            for i in range(4):
                t = (i + 1) / 5.0 - 0.5
                add_box(f"RF_CraneHangRib_{name}_{i}", hang_center_x + t * 4.3, hang_center_z,
                        9.98, 12.62, 0.14, 2.5, "RF_Steel")
        else:
            add_box(f"RF_SolidBox_CraneHang_{name}", hang_center_x, hang_center_z,
                    10.0, 12.6, 2.4, 4.3, cmat)
            for i in range(4):
                t = (i + 1) / 5.0 - 0.5
                add_box(f"RF_CraneHangRib_{name}_{i}", hang_center_x, hang_center_z + t * 4.3,
                        9.98, 12.62, 2.5, 0.14, "RF_Steel")


def build_ruins_and_skyline():
    rng = random.Random(20261228)

    # Leaning drowned tower ruins just beyond the rig on the diagonals.
    for idx, deg in enumerate((45.0, 135.0, 225.0, 315.0)):
        ang = math.radians(deg + rng.uniform(-6.0, 6.0))
        dist = rng.uniform(51.0, 56.0)
        cx, cz = math.cos(ang) * dist, math.sin(ang) * dist
        w = rng.uniform(7.0, 9.5)
        d = rng.uniform(7.0, 9.5)
        top = rng.uniform(4.5, 11.5)
        tilt_yaw = rng.uniform(-18.0, 18.0)
        tilt_roll = rng.uniform(-9.0, 9.0)
        h = top - WATER_TOP_Y
        cy = WATER_TOP_Y + h * 0.5
        add_obb(f"RF_Ruin_Leaning_{idx}", (cx, cy, cz), (w, h, d), "RF_DeckDark",
                yaw_deg=tilt_yaw, roll_deg=tilt_roll)
        add_obb(f"RF_Ruin_LeaningCrown_{idx}", (cx - 0.8, top + 0.3, cz + 0.5),
                (w * 0.55, 2.2, d * 0.6), "RF_Rust", yaw_deg=tilt_yaw + 8.0, roll_deg=tilt_roll)
        # Broken horizontal slabs / exposed floors on the sides.
        for j in range(2):
            yy = WATER_TOP_Y + h * rng.uniform(0.45, 0.8)
            add_obb(f"RF_Ruin_LeaningSlab_{idx}_{j}", (cx + rng.uniform(-2, 2), yy, cz + rng.uniform(-2, 2)),
                    (w * 0.5, 0.55, d * 1.15), "RF_Steel", yaw_deg=tilt_yaw + rng.uniform(-20, 20),
                    roll_deg=tilt_roll)
        # A couple of cyan rift slits facing the rig.
        for j in range(2):
            yy = rng.uniform(1.0, max(2.0, top - 2.0))
            px = cx * 0.86 + rng.uniform(-0.8, 0.8)
            pz = cz * 0.86 + rng.uniform(-0.8, 0.8)
            add_box(f"RF_Ruin_LeaningGlow_{idx}_{j}", px, pz, yy, yy + rng.uniform(1.3, 2.6),
                    rng.uniform(0.35, 0.6), rng.uniform(0.35, 0.6), "RF_RiftCyan",
                    yaw_deg=deg + 45.0)

    # Mid / far skyline ring of broken skyscrapers.
    placed = []
    tower_index = 0
    for attempt in range(600):
        if tower_index >= 34:
            break
        ang = rng.uniform(0, math.tau)
        dist = rng.uniform(47.0, 78.0)
        cx, cz = math.cos(ang) * dist, math.sin(ang) * dist
        cx = max(-80.0, min(80.0, cx))
        cz = max(-69.0, min(69.0, cz))
        w = rng.uniform(5.5, 11.5)
        d = rng.uniform(5.5, 11.5)
        # keep footprint inside the water plane bounds
        if abs(cx) + w * 0.7 > BOUND_X - 1.5 or abs(cz) + d * 0.7 > BOUND_Z - 1.5:
            continue
        # avoid crowding existing towers
        if any(math.hypot(cx - px, cz - pz) < (w + pw) * 0.68 for (px, pz, pw) in placed):
            continue
        placed.append((cx, cz, w))
        if dist < 56.0 and tower_index % 3 == 0:
            top = rng.uniform(2.5, 8.0)
        elif dist < 65.0:
            top = rng.uniform(7.0, 17.0)
        else:
            top = rng.uniform(12.0, 25.0)
        h = top - WATER_TOP_Y
        yaw = rng.uniform(-10.0, 10.0)
        tilt = rng.uniform(-3.5, 3.5) if dist > 58 else rng.uniform(-7.0, 7.0)
        cy = WATER_TOP_Y + h * 0.5
        mat = rng.choice(("RF_DeckDark", "RF_DeckDark", "RF_Steel", "RF_Rust"))
        add_obb(f"RF_Ruin_Tower_{tower_index:02d}", (cx, cy, cz), (w, h, d), mat,
                yaw_deg=yaw, roll_deg=tilt)
        # stepped broken crown
        crown_h = rng.uniform(1.8, 4.5)
        add_obb(f"RF_Ruin_Crown_{tower_index:02d}",
                (cx + rng.uniform(-0.8, 0.8), top + crown_h * 0.42, cz + rng.uniform(-0.8, 0.8)),
                (w * rng.uniform(0.42, 0.68), crown_h, d * rng.uniform(0.42, 0.68)),
                "RF_Steel" if mat == "RF_Rust" else "RF_Rust", yaw_deg=yaw, roll_deg=tilt)
        # A few window / rift slits on the tower face toward the arena.
        face_x, face_z = cx * 0.94, cz * 0.94
        if tower_index % 2 == 0:
            n_slits = rng.randint(1, 3)
            for j in range(n_slits):
                yy = rng.uniform(-2.0, max(-1.0, top - 2.5))
                add_box(f"RF_Ruin_Glow_{tower_index:02d}_{j}", face_x, face_z,
                        yy, yy + rng.uniform(1.2, 3.2), rng.uniform(0.36, 0.65),
                        rng.uniform(0.36, 0.65), "RF_RiftCyan", yaw_deg=rng.uniform(0, 90))
        # occasional broken crane jib on top
        if tower_index % 5 == 0:
            jx = cx + math.cos(ang) * rng.uniform(-1, 1)
            jz = cz + math.sin(ang) * rng.uniform(-1, 1)
            add_obb(f"RF_Ruin_Jib_{tower_index:02d}", (jx, top + crown_h + 1.4, jz),
                    (rng.uniform(6.0, 11.0), 0.45, 0.45), "RF_Rust",
                    yaw_deg=rng.uniform(0, 180), pitch_deg=rng.uniform(-10, 28))
        tower_index += 1

    # Flooded street debris and shattered slabs around the rig.
    for i in range(30):
        ang = rng.uniform(0, math.tau)
        dist = rng.uniform(39.5, 66.0)
        cx, cz = math.cos(ang) * dist, math.sin(ang) * dist
        cx = max(-80.0, min(80.0, cx))
        cz = max(-69.0, min(69.0, cz))
        w = rng.uniform(1.4, 4.2)
        d = rng.uniform(1.2, 3.2)
        h = rng.uniform(0.4, 1.3)
        mat = rng.choice(("RF_Rust", "RF_Steel", "RF_DeckDark", "RF_ContainerRed", "RF_ContainerTeal"))
        add_obb(f"RF_Debris_{i:02d}", (cx, rng.uniform(-8.3, -5.4), cz), (w, h, d), mat,
                yaw_deg=rng.uniform(0, 180), pitch_deg=rng.uniform(-25, 25), roll_deg=rng.uniform(-20, 20))
        if i % 6 == 0:
            add_box(f"RF_DebrisBeacon_{i:02d}", cx, cz, -6.6, -6.1, 0.75, 0.75, "RF_RiftCyan",
                    yaw_deg=rng.uniform(0, 90))

    # Far ruined skyline silhouettes beyond the water plane corners are not
    # possible inside the 170 x 150 bounds, so add four tall far corner towers
    # right at the water edge to frame the horizon.
    for idx, (sx, sz) in enumerate(((-1, 1), (1, 1), (-1, -1), (1, -1))):
        cx, cz = sx * 76.0, sz * 64.0
        top = rng.uniform(20.0, 26.0)
        h = top - WATER_TOP_Y
        add_obb(f"RF_Ruin_FarTower_{idx}", (cx, WATER_TOP_Y + h * 0.5, cz), (9.5, h, 9.5),
                "RF_DeckDark", yaw_deg=sgn if False else rng.uniform(-12, 12),
                roll_deg=rng.uniform(-5, 5))
        add_obb(f"RF_Ruin_FarCrown_{idx}", (cx, top + 1.2, cz), (4.5, 3.0, 4.5),
                "RF_Rust", yaw_deg=rng.uniform(0, 45))
        add_box(f"RF_Ruin_FarGlow_{idx}", cx * 0.97, cz * 0.97, top - 8.0, top - 1.5,
                0.55, 0.55, "RF_RiftCyan", yaw_deg=rng.uniform(0, 90))


def build_labels():
    for item in TEXT_LABELS:
        add_label_text(
            "RF_Label_" + item["name"], item["text"], item["cx"], item["cz"], item["y"],
            item["facing"], item["width"], item["height"],
        )
    # Deck legends stencilled flat on the main deck near each sector.
    flat = (
        ("RF_Label_NORTH", "NORTH TRAM STATION", 0.0, 28.97, 0.34, 7.0, 0.55, "S"),
        ("RF_Label_SOUTH", "SOUTH FREIGHT DOCK", 0.0, -27.55, 0.34, 7.0, 0.55, "N"),
        ("RF_Label_WEST", "WEST SCRAPYARD", -27.6, 0.0, 0.34, 5.5, 0.55, "E"),
        ("RF_Label_EAST", "EAST MAINTENANCE", 27.6, 0.0, 0.34, 6.0, 0.55, "W"),
        ("RF_Label_COMPACTOR", "COMPACTOR PIT", 0.0, 9.9, 0.34, 5.4, 0.52, "S"),
    )
    for name, text, cx, cz, y, width, height, facing in flat:
        add_label_text(name, text, cx, cz, y, facing, width, height)


# ---------------------------------------------------------------------------
# Build / export
# ---------------------------------------------------------------------------

def build_all():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = "METRIC"
    make_materials()
    build_base()
    build_hub_and_spokes()
    build_world_spawns()
    build_west_scrapyard()
    build_east_maintenance()
    build_north_tram_station()
    build_south_freight_dock()
    build_diagonal_corners()
    build_crane_and_catwalks()
    build_ruins_and_skyline()
    build_labels()


def summary():
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    gmin = [1e9, 1e9, 1e9]
    gmax = [-1e9, -1e9, -1e9]
    tris = 0
    for o in meshes:
        me = o.data
        me.calc_loop_triangles()
        tris += len(me.loop_triangles)
        for v in me.vertices:
            p = from_bl(v.co)
            for i in range(3):
                gmin[i] = min(gmin[i], p[i])
                gmax[i] = max(gmax[i], p[i])
    return len(meshes), tris, gmin, gmax


def export_fbx(path):
    for o in bpy.context.selected_objects:
        o.select_set(False)
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=path,
        use_selection=True,
        object_types={"MESH"},
        axis_forward="-Z",
        axis_up="Y",
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_NONE",
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        use_tspace=False,
        bake_anim=False,
        add_leaf_bones=False,
        path_mode="AUTO",
        embed_textures=False,
        use_custom_props=False,
    )


def write_layout(path):
    per_side = []
    for side, sx in (("W", -TEAM_SPAWN_X), ("E", TEAM_SPAWN_X)):
        for i, sz in enumerate(TEAM_SPAWN_Z):
            per_side.append({"team": side, "index": i, "x": sx, "z": sz})
    ffa = []
    for slot in range(16):
        ang = 2.0 * math.pi * slot / 16.0
        ffa.append({"slot": slot, "x": round(math.cos(ang) * FFA_RADIUS, 3),
                    "z": round(math.sin(ang) * FFA_RADIUS, 3)})
    data = {
        "arenaHalf": ARENA_HALF, "cornerCut": CORNER_CUT, "pitApothem": PIT_APOTHEM,
        "pitFloorY": PIT_FLOOR_Y, "rampInnerX": RAMP_INNER_X, "rampOuterX": RAMP_OUTER_X,
        "rampHalfWidth": RAMP_HALF_WIDTH, "ringLane": [RING_LANE_INNER, RING_LANE_OUTER],
        "waterTopY": WATER_TOP_Y, "teamSpawns": per_side, "ffaSpawns": ffa,
        "pickups": PICKUPS, "colliders": COLLIDERS,
    }
    with open(path, "w", encoding="utf-8") as f:
        json.dump(data, f, indent=2)
    print("layout ->", path)


def main():
    do_export = "--no-export" not in sys.argv
    build_all()
    count, tris, gmin, gmax = summary()
    print("RIFTYARD_BLOCKOUT objects=%d tris=%d bounds_min=%s bounds_max=%s" % (
        count, tris, [round(v, 3) for v in gmin], [round(v, 3) for v in gmax]))
    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
    write_layout(OUT_LAYOUT)
    if do_export:
        export_fbx(OUT_FBX)
        print("exported ->", OUT_FBX)


if __name__ == "__main__":
    main()
