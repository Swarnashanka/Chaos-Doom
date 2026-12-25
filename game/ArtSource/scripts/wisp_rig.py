"""Rig the prototype Wisp model and export the in-game FBX.

Source : <Prototype folder>/Heroes/Wisp.glb  (unrigged AI-generated mesh,
         single material, three packed 4K PBR textures)
Output : game/Assets/_Project/Art/Characters/Wisp/Wisp_Rigged.fbx
         game/ArtSource/work/Wisp_Rigged.blend

The prototype arrives with duplicate vertices along every UV seam / loose
island (36,147 verts before welding).  Welding at 1e-5 collapses it into one
connected 24,928-vert / 50,004-tri mesh so Blender's bone-heat solver can
bind it.

Skeleton: the same 24 deform bones as Rook and Kestrel (Quaternius Human_Base
naming: root, pelvis, spine_01..03, neck_01, Head, clavicle/upperarm/lowerarm/
hand, thigh/calf/foot/ball/ball_leaf, _l/_r).  Unity's humanoid mapper
recognises these names and the existing HumanAnimator controller drives the
rig without any changes.  Fingers are omitted: the prototype hands are static
relaxed hands that ride the hand bones.

Wisp's long scarf trails behind her left shoulder (prototype y > 0.086,
z > 0.70).  Bone heat would otherwise bind it to the left arm / head and
stretch it whenever she aims, so those vertices are pinned rigidly to
spine_03 after the automatic bind.

Run:
  blender -b --python game/ArtSource/scripts/wisp_rig.py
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
DEFAULT_INPUT = os.path.join(REPO_ROOT, "..", "Prototype Images for Chaos Doom", "Heroes", "Wisp.glb")
OUT_FBX = os.path.join(GAME_ROOT, "Assets", "_Project", "Art", "Characters", "Wisp", "Wisp_Rigged.fbx")
OUT_BLEND = os.path.join(GAME_ROOT, "ArtSource", "work", "Wisp_Rigged.blend")

SOURCE_HEIGHT = 1.0918
TARGET_HEIGHT = 1.8
SCALE = TARGET_HEIGHT / SOURCE_HEIGHT

# ---------------------------------------------------------------------------
# Skeleton landmarks in the prototype's own space (metres, before scaling):
# character faces -Y, +X is the character's LEFT, Z is up.  Wisp's body centre
# sits at x = -0.015 and her A-pose is slightly asymmetric (right sleeve sits
# wider than the left, wide stance with the left foot further in), so both
# sides are listed explicitly from orthographic renders + vertex slices.
# ---------------------------------------------------------------------------

def _skel():
    return [
        ("root",       (0.000,  0.000, 0.000), (0.000,  0.000, 0.140), None),
        ("pelvis",     (-0.015, -0.010, 0.605), (-0.015, -0.010, 0.685), "root"),
        ("spine_01",   (-0.015, -0.010, 0.685), (-0.015, -0.005, 0.750), "pelvis"),
        ("spine_02",   (-0.015, -0.005, 0.750), (-0.015, -0.005, 0.815), "spine_01"),
        ("spine_03",   (-0.015, -0.005, 0.815), (-0.015, -0.010, 0.895), "spine_02"),
        ("neck_01",    (-0.015, -0.010, 0.900), (-0.017, -0.015, 0.950), "spine_03"),
        ("Head",       (-0.017, -0.015, 0.950), (-0.018, -0.020, 1.070), "neck_01"),

        # Left arm (character's left = +X, shoulder joint 0.105 left of centre)
        ("clavicle_l",  (0.010, -0.008, 0.880), (0.090, 0.000, 0.880), "spine_03"),
        ("upperarm_l",  (0.090, 0.005, 0.878),  (0.122, 0.012, 0.742), "clavicle_l"),
        ("lowerarm_l",  (0.122, 0.012, 0.742),  (0.160, -0.005, 0.612), "upperarm_l"),
        ("hand_l",      (0.160, -0.005, 0.612), (0.180, -0.015, 0.512), "lowerarm_l"),

        # Right arm (character's right = -X, sleeve sits slightly wider)
        ("clavicle_r",  (-0.040, -0.008, 0.880), (-0.120, 0.000, 0.878), "spine_03"),
        ("upperarm_r",  (-0.120, 0.005, 0.878),  (-0.152, 0.012, 0.742), "clavicle_r"),
        ("lowerarm_r",  (-0.152, 0.012, 0.742),  (-0.186, -0.005, 0.612), "upperarm_r"),
        ("hand_r",      (-0.186, -0.005, 0.612), (-0.206, -0.015, 0.512), "lowerarm_r"),

        # Left leg (wide stance, slants outward from hip to ankle)
        ("thigh_l",     (0.040, -0.005, 0.610), (0.060, -0.020, 0.410), "pelvis"),
        ("calf_l",      (0.060, -0.020, 0.410), (0.096, 0.005, 0.110),  "thigh_l"),
        ("foot_l",      (0.096, 0.005, 0.110),  (0.100, -0.065, 0.035), "calf_l"),
        ("ball_l",      (0.100, -0.065, 0.035), (0.100, -0.115, 0.025), "foot_l"),
        ("ball_leaf_l", (0.100, -0.115, 0.025), (0.100, -0.150, 0.022), "ball_l"),

        # Right leg
        ("thigh_r",     (-0.070, -0.005, 0.610), (-0.088, -0.020, 0.410), "pelvis"),
        ("calf_r",      (-0.088, -0.020, 0.410), (-0.122, 0.005, 0.110),  "thigh_r"),
        ("foot_r",      (-0.122, 0.005, 0.110),  (-0.126, -0.065, 0.035), "calf_r"),
        ("ball_r",      (-0.126, -0.065, 0.035), (-0.126, -0.115, 0.025), "foot_r"),
        ("ball_leaf_r", (-0.126, -0.115, 0.025), (-0.126, -0.150, 0.022), "ball_r"),
    ]


# Rotate 180 deg about Z so the character faces +Y with its left side on -X,
# exactly matching Human_Base.fbx as it arrives in Blender.  Exporting the
# rigs through the same FBX settings then yields the same Unity facing/axes.
PREP = Matrix.Scale(SCALE, 4) @ Matrix.Rotation(math.pi, 4, 'Z')


def _is_scarf(co: Vector) -> bool:
    """The trailing scarf ribbon: behind the hoodie back, above the waist."""
    return co.y > 0.086 and co.z > 0.70


def main():
    input_path = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else DEFAULT_INPUT
    if not os.path.exists(input_path):
        raise SystemExit("Missing prototype Wisp GLB: " + input_path)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=input_path)
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    if len(meshes) != 1:
        raise SystemExit("Expected exactly one Wisp mesh, found %d" % len(meshes))
    mesh_ob = meshes[0]
    mesh_ob.name = "Wisp_Body"
    mesh_ob.data.name = "Wisp_Body"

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
        mat.name = "Wisp_Armor"

    # Weld duplicate vertices; colour/material stays per-loop so UV seams survive.
    bm = bmesh.new()
    bm.from_mesh(mesh_ob.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bm.to_mesh(mesh_ob.data)
    bm.free()
    mesh_ob.data.update()
    print("WISP weld: verts=%d polys=%d" % (len(mesh_ob.data.vertices), len(mesh_ob.data.polygons)))

    # Tag scarf vertices in prototype space before the PREP transform.
    scarf_indices = [v.index for v in mesh_ob.data.vertices if _is_scarf(v.co)]
    print("WISP scarf verts: %d" % len(scarf_indices))

    # Scale to the 1.8 m simulation height and rotate to export orientation.
    mesh_ob.data.transform(PREP)
    mesh_ob.data.update()

    # ---- Armature ---------------------------------------------------------
    arm_data = bpy.data.armatures.new("Wisp_Rig")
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

    # Pin the trailing scarf ribbon rigidly to the chest so arm swings don't
    # stretch it.
    chest = mesh_ob.vertex_groups.get("spine_03")
    if chest is None:
        chest = mesh_ob.vertex_groups.new(name="spine_03")
    scarf_set = set(scarf_indices)
    for vg in mesh_ob.vertex_groups:
        if vg.name == "spine_03":
            continue
        vg.remove(list(scarf_set))
    chest.add(list(scarf_set), 1.0, 'REPLACE')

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
    print("WISP rig: bones=%d groups=%d maxInfluences=%d" % (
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
    print("WISP blend saved:", OUT_BLEND)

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
    print("WISP fbx exported:", OUT_FBX, os.path.getsize(OUT_FBX), "bytes")


if __name__ == "__main__":
    main()
