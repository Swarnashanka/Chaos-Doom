"""Rig the prototype Lumen model and export the in-game FBX.

Source : <Prototype folder>/Heroes/Lumen.glb  (unrigged AI-generated mesh,
         single material, three packed PBR textures)
Output : game/Assets/_Project/Art/Characters/Lumen/Lumen_Rigged.fbx
         game/ArtSource/work/Lumen_Rigged.blend

The prototype arrives with duplicate vertices along every UV seam / loose
island (35,242 raw verts before welding).  Welding at 1e-5 collapses it into
one connected 24,977-vert / 49,986-tri mesh so Blender's bone-heat solver can
bind it.

Skeleton: the same 24 deform bones as Rook, Kestrel and Wisp (Quaternius
Human_Base naming: root, pelvis, spine_01..03, neck_01, Head,
clavicle/upperarm/lowerarm/hand, thigh/calf/foot/ball/ball_leaf, _l/_r).
Unity's humanoid mapper recognises these names and the existing
HumanAnimator controller drives the rig without any changes.  Fingers are
omitted: the prototype hands are static relaxed hands that ride the hand
bones.

Lumen wears a long ceremonial coat whose skirt flares out around both thighs
and carries a two-lantern pack behind her shoulders.  Bone heat would bind the
skirt to the leg bones (splitting it when she runs) and the lantern pack to
the arms / head (swinging whenever she aims), so after the automatic bind:
  - the coat skirt (UV islands below the belt, z 0.395..0.735) is pinned
    rigidly to pelvis;
  - the lantern pack (behind the torso, prototype y > 0.080 and z > 0.640) is
    pinned rigidly to spine_03.

Run:
  blender -b --python game/ArtSource/scripts/lumen_rig.py
"""
from __future__ import annotations

import math
import os
import sys
from collections import defaultdict

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
GAME_ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
REPO_ROOT = os.path.abspath(os.path.join(GAME_ROOT, ".."))
DEFAULT_INPUT = os.path.join(REPO_ROOT, "..", "Prototype Images for Chaos Doom", "Heroes", "Lumen.glb")
OUT_FBX = os.path.join(GAME_ROOT, "Assets", "_Project", "Art", "Characters", "Lumen", "Lumen_Rigged.fbx")
OUT_BLEND = os.path.join(GAME_ROOT, "ArtSource", "work", "Lumen_Rigged.blend")

SOURCE_HEIGHT = 1.1378
TARGET_HEIGHT = 1.8
SCALE = TARGET_HEIGHT / SOURCE_HEIGHT

# ---------------------------------------------------------------------------
# Skeleton landmarks in the prototype's own space (metres, before scaling):
# character faces -Y, +X is the character's LEFT, Z is up.  Lumen is
# symmetric around x = 0 in a relaxed A-pose, listed from orthographic renders
# + vertex slices of the welded mesh.
# ---------------------------------------------------------------------------

def _skel():
    return [
        ("root",       (0.000,  0.000, 0.000), (0.000,  0.000, 0.150), None),
        ("pelvis",     (0.000,  0.000, 0.635), (0.000, -0.005, 0.715), "root"),
        ("spine_01",   (0.000, -0.005, 0.715), (0.000, -0.015, 0.790), "pelvis"),
        ("spine_02",   (0.000, -0.015, 0.790), (0.000, -0.020, 0.860), "spine_01"),
        ("spine_03",   (0.000, -0.020, 0.860), (0.000, -0.015, 0.940), "spine_02"),
        ("neck_01",    (0.000, -0.005, 0.955), (0.000, -0.005, 1.000), "spine_03"),
        ("Head",       (0.000, -0.005, 1.000), (0.000, -0.015, 1.120), "neck_01"),

        # Left arm (character's left = +X, A-pose down to the hand at z ~0.52)
        ("clavicle_l",  (0.022, -0.005, 0.910), (0.092, 0.003, 0.915), "spine_03"),
        ("upperarm_l",  (0.105, 0.003, 0.915),  (0.160, 0.000, 0.800), "clavicle_l"),
        ("lowerarm_l",  (0.160, 0.000, 0.800),  (0.248, -0.030, 0.640), "upperarm_l"),
        ("hand_l",      (0.248, -0.030, 0.640), (0.278, -0.045, 0.530), "lowerarm_l"),

        # Right arm (mirrored around x = 0)
        ("clavicle_r",  (-0.022, -0.005, 0.910), (-0.092, 0.003, 0.915), "spine_03"),
        ("upperarm_r",  (-0.105, 0.003, 0.915),  (-0.160, 0.000, 0.800), "clavicle_r"),
        ("lowerarm_r",  (-0.160, 0.000, 0.800),  (-0.248, -0.030, 0.640), "upperarm_r"),
        ("hand_r",      (-0.248, -0.030, 0.640), (-0.278, -0.045, 0.530), "lowerarm_r"),

        # Left leg
        ("thigh_l",     (0.064, 0.002, 0.630), (0.086, -0.008, 0.350), "pelvis"),
        ("calf_l",      (0.086, -0.008, 0.350), (0.105, 0.012, 0.120), "thigh_l"),
        ("foot_l",      (0.105, 0.012, 0.120),  (0.105, -0.055, 0.032), "calf_l"),
        ("ball_l",      (0.105, -0.055, 0.032), (0.105, -0.095, 0.024), "foot_l"),
        ("ball_leaf_l", (0.105, -0.095, 0.024), (0.105, -0.128, 0.020), "ball_l"),

        # Right leg
        ("thigh_r",     (-0.064, 0.002, 0.630), (-0.086, -0.008, 0.350), "pelvis"),
        ("calf_r",      (-0.086, -0.008, 0.350), (-0.105, 0.012, 0.120), "thigh_r"),
        ("foot_r",      (-0.105, 0.012, 0.120),  (-0.105, -0.055, 0.032), "calf_r"),
        ("ball_r",      (-0.105, -0.055, 0.032), (-0.105, -0.095, 0.024), "foot_r"),
        ("ball_leaf_r", (-0.105, -0.095, 0.024), (-0.105, -0.128, 0.020), "ball_r"),
    ]


# Rotate 180 deg about Z so the character faces +Y with its left side on -X,
# exactly matching Human_Base.fbx as it arrives in Blender.  Exporting the
# rigs through the same FBX settings then yields the same Unity facing/axes.
PREP = Matrix.Scale(SCALE, 4) @ Matrix.Rotation(math.pi, 4, 'Z')


def _is_lantern(co: Vector) -> bool:
    """The twin-lantern pack behind Lumen's shoulders (clear of the coat)."""
    return co.y > 0.080 and co.z > 0.640


def _skirt_indices(mesh):
    """Collect every vertex belonging to the coat-skirt UV islands.

    The skirt is a set of UV islands that sit wholly in the band below the
    belt (z 0.395..0.735) and inside the coat's silhouette.  Selecting whole
    UV islands avoids cutting through panels at the hem and keeps the legs
    and hands out of the selection.
    """
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bm.verts.ensure_lookup_table()
    bm.faces.ensure_lookup_table()
    uv_layer = bm.loops.layers.uv.active
    if uv_layer is None:
        bm.free()
        raise SystemExit("Lumen mesh has no UV layer; cannot detect the skirt islands")

    def uvkey(loop):
        uv = loop[uv_layer].uv
        return (round(uv.x, 4), round(uv.y, 4))

    corner = defaultdict(list)
    for face in bm.faces:
        for loop in face.loops:
            corner[(loop.vert.index, uvkey(loop))].append(face.index)

    parent = list(range(len(bm.faces)))

    def find(a):
        while parent[a] != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a

    def union(a, b):
        ra, rb = find(a), find(b)
        if ra != rb:
            parent[ra] = rb

    for faces in corner.values():
        for i in range(1, len(faces)):
            union(faces[0], faces[i])

    islands = defaultdict(list)
    for face in bm.faces:
        islands[find(face.index)].append(face)

    selected = set()
    island_count = 0
    selected_verts = {}
    for faces in islands.values():
        pts = [v.co for f in faces for v in f.verts]
        min_z = min(p.z for p in pts)
        max_z = max(p.z for p in pts)
        max_abs_x = max(abs(p.x) for p in pts)
        min_y = min(p.y for p in pts)
        max_y = max(p.y for p in pts)
        if min_z >= 0.395 and max_z <= 0.735 and max_abs_x <= 0.19 and min_y >= -0.145 and max_y <= 0.142:
            island_count += 1
            for f in faces:
                for v in f.verts:
                    selected.add(v.index)
    bm.free()
    return sorted(selected), island_count


def main():
    input_path = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else DEFAULT_INPUT
    if not os.path.exists(input_path):
        raise SystemExit("Missing prototype Lumen GLB: " + input_path)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=input_path)
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    if len(meshes) != 1:
        raise SystemExit("Expected exactly one Lumen mesh, found %d" % len(meshes))
    mesh_ob = meshes[0]
    mesh_ob.name = "Lumen_Body"
    mesh_ob.data.name = "Lumen_Body"

    # Remove any helper nodes the importer created and flatten the mesh.
    for o in list(bpy.data.objects):
        if o is not mesh_ob:
            bpy.data.objects.remove(o, do_unlink=True)
    for o in bpy.data.objects:
        o.select_set(False)
    mesh_ob.select_set(True)
    bpy.context.view_layer.objects.active = mesh_ob
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # Deliverable structure: one mesh, one material, one UV map.
    while len(mesh_ob.material_slots) > 1:
        mesh_ob.active_material_index = len(mesh_ob.material_slots) - 1
        bpy.ops.object.material_slot_remove()
    mat = mesh_ob.data.materials[0] if mesh_ob.data.materials else None
    if mat is not None:
        mat.name = "Lumen_Armor"

    # Weld duplicate vertices; colour/material stays per-loop so UV seams survive.
    bm = bmesh.new()
    bm.from_mesh(mesh_ob.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bm.to_mesh(mesh_ob.data)
    bm.free()
    mesh_ob.data.update()
    print("LUMEN weld: verts=%d polys=%d" % (len(mesh_ob.data.vertices), len(mesh_ob.data.polygons)))

    # Tag pinned vertices in prototype space before the PREP transform.
    lantern_indices = [v.index for v in mesh_ob.data.vertices if _is_lantern(v.co)]
    skirt_indices, skirt_islands = _skirt_indices(mesh_ob.data)
    print("LUMEN lantern verts: %d" % len(lantern_indices))
    print("LUMEN skirt verts: %d islands=%d" % (len(skirt_indices), skirt_islands))

    # Scale to the 1.8 m simulation height and rotate to export orientation.
    mesh_ob.data.transform(PREP)
    mesh_ob.data.update()

    # ---- Armature ---------------------------------------------------------
    arm_data = bpy.data.armatures.new("Lumen_Rig")
    arm_ob = bpy.data.objects.new("Armature", arm_data)
    bpy.context.scene.collection.objects.link(arm_ob)
    bpy.context.view_layer.objects.active = arm_ob
    arm_ob.select_set(True)
    mesh_ob.select_set(False)
    bpy.ops.object.mode_set(mode='EDIT')
    ebs = {}
    for name, head, tail, parent in _skel():
        eb = arm_data.edit_bones.new(name)
        eb.head = PREP @ Vector(head)
        eb.tail = PREP @ Vector(tail)
        eb.use_deform = name != "root"
        ebs[name] = eb
    for name, head, tail, parent in _skel():
        if parent:
            ebs[name].parent = ebs[parent]
            ebs[name].use_connect = False
    bpy.ops.armature.select_all(action='SELECT')
    bpy.ops.armature.calculate_roll(type='GLOBAL_POS_Z')
    bpy.ops.object.mode_set(mode='OBJECT')

    # ---- Bind with bone-heat automatic weights ---------------------------
    for o in bpy.data.objects:
        o.select_set(False)
    mesh_ob.select_set(True)
    arm_ob.select_set(True)
    bpy.context.view_layer.objects.active = arm_ob
    bpy.ops.object.parent_set(type='ARMATURE_AUTO')
    bpy.context.view_layer.objects.active = mesh_ob
    arm_ob.select_set(False)

    # Pin the skirt to the pelvis and the lantern pack to the chest.
    def pin(bone_name, indices):
        group = mesh_ob.vertex_groups.get(bone_name)
        if group is None:
            group = mesh_ob.vertex_groups.new(name=bone_name)
        index_set = set(indices)
        for vg in mesh_ob.vertex_groups:
            if vg.name == bone_name:
                continue
            vg.remove(list(index_set))
        group.add(list(index_set), 1.0, 'REPLACE')

    pin("pelvis", skirt_indices)
    pin("spine_03", lantern_indices)

    bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL', limit=4)
    bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL', lock_active=False)

    # Drop any empty groups (root is non-deforming so it must not carry weights).
    if "root" in mesh_ob.vertex_groups:
        mesh_ob.vertex_groups.remove(mesh_ob.vertex_groups["root"])
    for vg in list(mesh_ob.vertex_groups):
        used = any(any(g.group == vg.index and g.weight > 0.0 for g in v.groups) for v in mesh_ob.data.vertices)
        if not used:
            mesh_ob.vertex_groups.remove(vg)

    unweighted = sum(1 for v in mesh_ob.data.vertices if not any(g.weight > 0.0001 for g in v.groups))
    max_inf = max(sum(1 for g in v.groups if g.weight > 0.0001) for v in mesh_ob.data.vertices)
    if unweighted:
        raise SystemExit("Rig has %d unweighted vertices" % unweighted)
    print("LUMEN rig: bones=%d groups=%d maxInfluences=%d" % (
        len(arm_data.bones), len(mesh_ob.vertex_groups), max_inf))

    # Make sure the mesh is in rest position and armature modifier is the only modifier.
    for pb in arm_ob.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)
    for o in bpy.data.objects:
        o.select_set(False)
    mesh_ob.select_set(True)
    arm_ob.select_set(True)
    bpy.context.view_layer.objects.active = arm_ob

    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    os.makedirs(os.path.dirname(OUT_FBX), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
    print("LUMEN blend saved:", OUT_BLEND)

    bpy.ops.export_scene.fbx(
        filepath=OUT_FBX,
        use_selection=True,
        object_types={'ARMATURE', 'MESH'},
        apply_scale_options='FBX_SCALE_ALL',
        axis_forward='-Z',
        axis_up='Y',
        add_leaf_bones=False,
        primary_bone_axis='Y',
        secondary_bone_axis='X',
        armature_nodetype='NULL',
        use_armature_deform_only=True,
        bake_anim=False,
        use_mesh_modifiers=False,   # keep the Armature modifier as skin, not baked
        mesh_smooth_type='FACE',
        use_custom_props=False,
        path_mode='AUTO',
        embed_textures=False,
    )
    print("LUMEN fbx exported:", OUT_FBX, os.path.getsize(OUT_FBX), "bytes")


if __name__ == "__main__":
    main()
