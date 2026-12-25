"""Prepare the 12 prototype primary weapon GLBs as held-weapon FBX files.

Inputs : <Prototype folder>/Weapons/*.glb (all 12 primary weapons)
Outputs: game/Assets/_Project/Art/Weapons/<Name>/<Name>.fbx

Every prototype arrives as one ~50,000-triangle mesh with a single material
and three packed 4K textures, upright in Blender (+Z up).  Most have their
muzzle at -X, but Arc Coil and Ricochet are modelled pointing along -Y and the
Pulsebow is a vertical bow that shoots along +X; those get a pre-rotation so
all 12 share one engine convention.  Unity's FBX importer flips X, so the mesh
is turned 180 degrees about Z before export.  The engine convention
(CombatantHuman.ComputeMuzzle) is muzzle -X, top +Z, pistol-grip palm point at
the origin, so this script:

  * applies the glTF node transform,
  * applies the per-weapon pre-rotation into the shared -X muzzle frame,
  * scales the mesh to a real-world size (target overall dimension),
  * turns it 180 degrees about Z so Unity's X flip puts the muzzle at -X,
  * translates the pistol-grip palm point to the origin,
  * strips the packed textures from the material (Unity remaps the FBX to its
    baked Standard material by name; see WeaponPipeline.cs),
  * exports Y-up FBX with the same axis settings as Human_Base / Rook.

Unity result: X = length (muzzle at -X), Y = thickness, Z = height (+Z up).

Run:  blender -b --python game/ArtSource/scripts/weapon_export.py
"""
from __future__ import annotations

import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
GAME_ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
REPO_ROOT = os.path.abspath(os.path.join(GAME_ROOT, ".."))
PROTO_DIR = os.path.join(REPO_ROOT, "..", "Prototype Images for Chaos Doom", "Weapons")
ART_WEAPONS = os.path.join(GAME_ROOT, "Assets", "_Project", "Art", "Weapons")

# folder, prototype file, output mesh/material name, target overall size (m,
# longest dimension after pre-rotation), pre-rotation about Z (degrees) that
# brings the weapon muzzle to -X, and the palm point in the imported Blender
# mesh space before pre-rotation (metres).
WEAPONS = (
    {
        "folder": "VK7_Chatter",
        "glb": "VK-7 Chatter.glb",
        "name": "VK7_Chatter",
        "material": "VK7_Armor",
        "target_length": 0.82,
        "palm": (0.237, 0.0, 0.154),
        "pre_rotate_z": 0.0,
    },
    {
        "folder": "Lobber",
        "glb": "Lobber.glb",
        "name": "Lobber",
        "material": "Lobber_Armor",
        "target_length": 0.36,
        "palm": (0.267, 0.0, 0.272),
        "pre_rotate_z": 0.0,
    },
    {
        "folder": "Pocket_Storm",
        "glb": "Pocket Storm.glb",
        "name": "Pocket_Storm",
        "material": "PocketStorm_Armor",
        "target_length": 0.58,
        "palm": (0.255, 0.0, 0.11),
        "pre_rotate_z": 0.0,
    },
    {
        "folder": "Double_Trouble",
        "glb": "Double Trouble.glb",
        "name": "Double_Trouble",
        "material": "DoubleTrouble_Armor",
        "target_length": 0.72,
        "palm": (0.28, 0.0, 0.14),
        "pre_rotate_z": 0.0,
    },
    {
        "folder": "Longlook",
        "glb": "Longlook.glb",
        "name": "Longlook",
        "material": "Longlook_Armor",
        "target_length": 1.12,
        "palm": (0.235, 0.0, 0.095),
        "pre_rotate_z": 0.0,
    },
    {
        "folder": "Naildriver",
        "glb": "NailDriver.glb",
        "name": "Naildriver",
        "material": "Naildriver_Armor",
        "target_length": 1.05,
        "palm": (0.31, 0.0, 0.13),
        "pre_rotate_z": 0.0,
    },
    {
        "folder": "Whisper",
        "glb": "Whisper.glb",
        "name": "Whisper",
        "material": "Whisper_Armor",
        "target_length": 1.20,
        "palm": (0.21, 0.0, 0.09),
        "pre_rotate_z": 0.0,
    },
    {
        "folder": "Pulsebow",
        "glb": "Pulsebow.glb",
        "name": "Pulsebow",
        "material": "Pulsebow_Armor",
        "target_length": 0.92,
        "palm": (0.0, 0.0, 0.53),
        "pre_rotate_z": 180.0,
    },
    {
        "folder": "Ricochet",
        "glb": "Ricochet.glb",
        "name": "Ricochet",
        "material": "Ricochet_Armor",
        "target_length": 0.48,
        "palm": (-0.015, 0.24, 0.12),
        "pre_rotate_z": -90.0,
    },
    {
        "folder": "Needler",
        "glb": "Needler.glb",
        "name": "Needler",
        "material": "Needler_Armor",
        "target_length": 0.82,
        "palm": (0.30, 0.0, 0.12),
        "pre_rotate_z": 0.0,
    },
    {
        "folder": "Arc_Coil",
        "glb": "Arc Coil.glb",
        "name": "Arc_Coil",
        "material": "ArcCoil_Armor",
        "target_length": 1.00,
        "palm": (-0.01, 0.16, 0.11),
        "pre_rotate_z": -90.0,
    },
    {
        "folder": "Boomtube",
        "glb": "Boomtube.glb",
        "name": "Boomtube",
        "material": "Boomtube_Armor",
        "target_length": 1.05,
        "palm": (0.265, 0.0, 0.145),
        "pre_rotate_z": 0.0,
    },
)


def prepare_one(spec: dict) -> str:
    input_path = os.path.join(PROTO_DIR, spec["glb"])
    if not os.path.exists(input_path):
        raise SystemExit("Missing prototype weapon GLB: " + input_path)
    out_dir = os.path.join(ART_WEAPONS, spec["folder"])
    os.makedirs(out_dir, exist_ok=True)
    out_fbx = os.path.join(out_dir, spec["name"] + ".fbx")

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=input_path)

    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    if len(meshes) != 1:
        raise SystemExit("Expected exactly one mesh in %s, found %d" % (spec["glb"], len(meshes)))
    mesh_ob = meshes[0]

    for o in list(bpy.data.objects):
        if o is not mesh_ob:
            bpy.data.objects.remove(o, do_unlink=True)
    for o in bpy.data.objects:
        o.select_set(False)
    mesh_ob.select_set(True)
    bpy.context.view_layer.objects.active = mesh_ob
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # Leave one clean material slot whose name Unity can remap to the baked
    # Standard material.  Dropping the packed texture nodes keeps the FBX at
    # mesh-only size.
    mat_name = spec["material"]
    for slot in list(mesh_ob.material_slots):
        slot.material = None
    for mat in list(bpy.data.materials):
        bpy.data.materials.remove(mat)
    mat = bpy.data.materials.new(mat_name)
    mat.use_nodes = False
    mat.diffuse_color = (0.35, 0.36, 0.40, 1.0)
    mesh_ob.data.materials.clear()
    mesh_ob.data.materials.append(mat)

    # Bring the muzzle onto -X (Arc Coil / Ricochet point along -Y, Pulsebow
    # shoots along +X) before measuring the grip and overall size.
    pre_rotate = Matrix.Rotation(math.radians(spec["pre_rotate_z"]), 4, "Z")
    if spec["pre_rotate_z"] != 0.0:
        mesh_ob.data.transform(pre_rotate)
        mesh_ob.data.update()
    palm = pre_rotate @ Vector(spec["palm"])

    coords = [v.co for v in mesh_ob.data.vertices]
    min_x = min(c.x for c in coords)
    max_x = max(c.x for c in coords)
    min_y = min(c.y for c in coords)
    max_y = max(c.y for c in coords)
    min_z = min(c.z for c in coords)
    max_z = max(c.z for c in coords)
    raw_length = max(max_x - min_x, max_y - min_y, max_z - min_z)
    scale = spec["target_length"] / raw_length

    # final = Rz(180) * scale * (p - palm): rotate so Unity's X flip lands the
    # muzzle at -X, up stays +Z, and the grip palm sits at the origin.
    mesh_ob.data.transform(Matrix.Rotation(math.pi, 4, "Z") @ Matrix.Scale(scale, 4) @ Matrix.Translation(-palm))
    mesh_ob.data.update()
    mesh_ob.name = spec["name"]
    mesh_ob.data.name = spec["name"] + "_Mesh"

    coords = [v.co for v in mesh_ob.data.vertices]
    mn = Vector((min(c.x for c in coords), min(c.y for c in coords), min(c.z for c in coords)))
    mx = Vector((max(c.x for c in coords), max(c.y for c in coords), max(c.z for c in coords)))
    print("WEAPON %s verts=%d tris=%d rawMax=%.3f scale=%.4f min=%s max=%s dims=%s" % (
        spec["name"], len(mesh_ob.data.vertices), len(mesh_ob.data.polygons),
        raw_length, scale,
        tuple(round(v, 3) for v in mn), tuple(round(v, 3) for v in mx),
        tuple(round(v, 3) for v in (mx - mn))))

    for o in bpy.data.objects:
        o.select_set(False)
    mesh_ob.select_set(True)
    bpy.context.view_layer.objects.active = mesh_ob

    bpy.ops.export_scene.fbx(
        filepath=out_fbx,
        use_selection=True,
        object_types={"MESH"},
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        add_leaf_bones=False,
        bake_anim=False,
        use_mesh_modifiers=False,
        mesh_smooth_type="FACE",
        use_custom_props=False,
        path_mode="AUTO",
        embed_textures=False,
    )
    print("WEAPON fbx exported:", out_fbx, os.path.getsize(out_fbx), "bytes")
    return out_fbx


def main() -> None:
    for spec in WEAPONS:
        prepare_one(spec)


if __name__ == "__main__":
    main()
