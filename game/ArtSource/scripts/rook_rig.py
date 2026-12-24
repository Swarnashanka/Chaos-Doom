"""Rig the prototype Rook model and export the in-game FBX.

Source : <Prototype folder>/Heroes/Rook.glb  (unrigged AI-generated mesh,
         single material, three packed 4K PBR textures)
Output : game/Assets/_Project/Art/Characters/Rook/Rook_Rigged.fbx
         game/ArtSource/work/Rook_Rigged.blend

The prototype arrives with duplicate vertices along every UV seam / loose
island (40,855 verts, 2,057 components, 28,024 boundary edges).  Welding at
1e-5 collapses it into one closed 24,980-vert / 50,000-tri mesh so Blender's
bone-heat solver can bind it.

Skeleton: 24 deform bones following the Quaternius Human_Base naming scheme
(root, pelvis, spine_01..03, neck_01, Head, clavicle/upperarm/lowerarm/hand,
thigh/calf/foot/ball/ball_leaf, _l/_r).  Unity's humanoid mapper recognises
these names and the existing HumanAnimator controller drives the rig without
any changes.  Fingers are intentionally omitted: the prototype hands are
modelled as static gloves and Unity treats fingers as optional bones.

Run:
  blender -b --python game/ArtSource/scripts/rook_rig.py
"""
from __future__ import annotations

import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
GAME_ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
REPO_ROOT = os.path.abspath(os.path.join(GAME_ROOT, ".."))
DEFAULT_INPUT = os.path.join(REPO_ROOT, "..", "Prototype Images for Chaos Doom", "Heroes", "Rook.glb")
OUT_FBX = os.path.join(GAME_ROOT, "Assets", "_Project", "Art", "Characters", "Rook", "Rook_Rigged.fbx")
OUT_BLEND = os.path.join(GAME_ROOT, "ArtSource", "work", "Rook_Rigged.blend")

SOURCE_HEIGHT = 1.0818
TARGET_HEIGHT = 1.8
SCALE = TARGET_HEIGHT / SOURCE_HEIGHT

# ---------------------------------------------------------------------------
# Skeleton landmarks in the prototype's own space (metres, before scaling):
# character faces -Y, +X is the character's LEFT, Z is up.  Joint centres were
# measured from orthographic renders + vertex slices of the welded mesh.
# ---------------------------------------------------------------------------

def _skel():
    joints = [
        ("root",       (0.0, 0.0, 0.0),       (0.0, 0.0, 0.14),     None),
        ("pelvis",     (0.0, 0.015, 0.625),   (0.0, 0.012, 0.695),  "root"),
        ("spine_01",   (0.0, 0.012, 0.695),   (0.0, 0.010, 0.765),  "pelvis"),
        ("spine_02",   (0.0, 0.010, 0.765),   (0.0, 0.010, 0.845),  "spine_01"),
        ("spine_03",   (0.0, 0.010, 0.845),   (0.0, 0.010, 0.945),  "spine_02"),
        ("neck_01",    (0.0, 0.010, 0.955),   (0.0, 0.000, 0.995),  "spine_03"),
        ("Head",       (0.0, 0.000, 0.995),   (0.0, -0.005, 1.075), "neck_01"),
    ]

    def side_chain(suffix: str, sx: float):
        def p(x, y, z):
            return (x * sx, y, z)

        return [
            (f"clavicle_{suffix}",  p(0.030, 0.012, 0.900), p(0.180, 0.016, 0.888), "spine_03"),
            (f"upperarm_{suffix}",  p(0.197, 0.018, 0.875), p(0.242, 0.030, 0.748), f"clavicle_{suffix}"),
            (f"lowerarm_{suffix}",  p(0.242, 0.030, 0.748), p(0.270, -0.030, 0.615), f"upperarm_{suffix}"),
            (f"hand_{suffix}",      p(0.270, -0.030, 0.615), p(0.264, -0.058, 0.548), f"lowerarm_{suffix}"),
            (f"thigh_{suffix}",     p(0.100, 0.020, 0.625), p(0.122, 0.010, 0.385), "pelvis"),
            (f"calf_{suffix}",      p(0.122, 0.010, 0.385), p(0.165, 0.045, 0.105), f"thigh_{suffix}"),
            (f"foot_{suffix}",      p(0.165, 0.045, 0.105), p(0.165, -0.055, 0.030), f"calf_{suffix}"),
            (f"ball_{suffix}",      p(0.165, -0.055, 0.030), p(0.165, -0.105, 0.025), f"foot_{suffix}"),
            (f"ball_leaf_{suffix}", p(0.165, -0.105, 0.025), p(0.165, -0.150, 0.022), f"ball_{suffix}"),
        ]

    joints.extend(side_chain("l", 1.0))
    joints.extend(side_chain("r", -1.0))
    return joints


# Rotate 180 deg about Z so the character faces +Y with its left side on -X,
# exactly matching Human_Base.fbx as it arrives in Blender.  Exporting both
# rigs through the same FBX settings then yields the same Unity facing/axes.
PREP = Matrix.Scale(SCALE, 4) @ Matrix.Rotation(math.pi, 4, 'Z')


def main():
    input_path = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else DEFAULT_INPUT
    if not os.path.exists(input_path):
        raise SystemExit("Missing prototype Rook GLB: " + input_path)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=input_path)
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    if len(meshes) != 1:
        raise SystemExit("Expected exactly one Rook mesh, found %d" % len(meshes))
    mesh_ob = meshes[0]
    mesh_ob.name = "Rook_Body"
    mesh_ob.data.name = "Rook_Body"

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
    for slot in list(mesh_ob.material_slots):
        pass
    while len(mesh_ob.material_slots) > 1:
        mesh_ob.active_material_index = len(mesh_ob.material_slots) - 1
        bpy.ops.object.material_slot_remove()
    mat = mesh_ob.data.materials[0] if mesh_ob.data.materials else None
    if mat is not None:
        mat.name = "Rook_Armor"

    # Weld duplicate vertices; colour/material stays per-loop so UV seams survive.
    bm = bmesh.new()
    bm.from_mesh(mesh_ob.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bm.to_mesh(mesh_ob.data)
    bm.free()
    mesh_ob.data.update()
    print("ROOK weld: verts=%d polys=%d" % (len(mesh_ob.data.vertices), len(mesh_ob.data.polygons)))

    # Scale to the 1.8 m simulation height and rotate to export orientation.
    mesh_ob.data.transform(PREP)
    mesh_ob.data.update()

    # ---- Armature ---------------------------------------------------------
    arm_data = bpy.data.armatures.new("Rook_Rig")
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
    print("ROOK rig: bones=%d groups=%d maxInfluences=%d" % (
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
    print("ROOK blend saved:", OUT_BLEND)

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
    print("ROOK fbx exported:", OUT_FBX, os.path.getsize(OUT_FBX), "bytes")


if __name__ == "__main__":
    main()
