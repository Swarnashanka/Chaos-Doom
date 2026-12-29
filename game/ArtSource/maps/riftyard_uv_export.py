"""Rebuilds Riftyard world-space UVs and exports the geometry FBX for Unity.

The blockout FBX originally carried a per-object 0..1 unwrap, which stretches a
texture differently on every box.  This script rewrites every mesh's UVMap with
a world-space box projection at a fixed texel density per material, so tiling
textures line up seamlessly across objects and every surface gets the same
real-world tile size:

    RF_Deck / RF_DeckDark   4.0 m      RF_CraneYellow   2.0 m
    RF_Steel / RF_Rust      2.0 m      RF_Hazard        1.5 m
    RF_Container*           2.0 m      RF_RiftCyan      1.0 m
    RF_PitRed               1.0 m      RF_VoidWater     6.0 m
    RF_Label                1.0 m

Material names and all object transforms are left untouched (MatchBootstrap
keys colliders and colours off those names).

Usage:
    # From the generated advanced blockout .blend:
    blender -b game/ArtSource/Riftyard_Blockout.blend --python \\
        game/ArtSource/maps/riftyard_uv_export.py -- <out.fbx>
    # Or re-UV an existing FBX:
    blender -b --python game/ArtSource/maps/riftyard_uv_export.py -- \\
        <out.fbx> --from-fbx <original.fbx> [--verify <reference.fbx>]
"""

import json
import math
import os
import sys

import bpy
from mathutils import Vector

TILE_BY_MATERIAL = [
    ("RF_DeckDark", 4.0),
    ("RF_Deck", 4.0),
    ("RF_Steel", 2.0),
    ("RF_Rust", 2.0),
    ("RF_Container", 2.0),
    ("RF_CraneYellow", 2.0),
    ("RF_Hazard", 1.5),
    ("RF_PitRed", 1.0),
    ("RF_RiftCyan", 1.0),
    ("RF_VoidWater", 6.0),
    ("RF_Label", 1.0),
]


def tile_for_material(name):
    for key, tile in TILE_BY_MATERIAL:
        if key.lower() in name.lower():
            return tile
    return 2.0


def mesh_materials(obj):
    return [m.name for m in obj.data.materials if m is not None]


def rebuild_uvs():
    bpy.context.view_layer.update()
    changed = 0
    for obj in bpy.data.objects:
        if obj.type != "MESH":
            continue
        me = obj.data
        mats = mesh_materials(obj)
        mw = obj.matrix_world
        nm = mw.to_3x3().inverted().transposed()

        layer = me.uv_layers.active
        if layer is None:
            layer = me.uv_layers.new(name="UVMap")
        layer.name = "UVMap"
        uv = layer.data

        verts = me.vertices
        for poly in me.polygons:
            mat_name = mats[poly.material_index] if poly.material_index < len(mats) else ""
            tile = tile_for_material(mat_name)
            wn = (nm @ poly.normal)
            ax, ay, az = abs(wn.x), abs(wn.y), abs(wn.z)
            for li in poly.loop_indices:
                co = mw @ verts[me.loops[li].vertex_index].co
                if ax >= ay and ax >= az:
                    u, v = co.y, co.z
                elif ay >= ax and ay >= az:
                    u, v = co.x, co.z
                else:
                    u, v = co.x, co.y
                uv[li].uv = (u / tile, v / tile)
        changed += 1
        me.update()
    print("UV rebuilt on", changed, "meshes")


def strip_non_meshes():
    removed = 0
    for obj in list(bpy.data.objects):
        if obj.type != "MESH":
            bpy.data.objects.remove(obj, do_unlink=True)
            removed += 1
    print("removed non-mesh objects:", removed)


def export_fbx(path):
    bpy.ops.object.select_all(action="DESELECT")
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
    print("exported", path, os.path.getsize(path), "bytes")


def snapshot_fbx(path):
    """Imports an FBX into an empty scene and returns a comparable summary."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    bpy.context.view_layer.update()
    data = {}
    gmin = [1e9, 1e9, 1e9]
    gmax = [-1e9, -1e9, -1e9]
    total_tris = 0
    for obj in sorted(bpy.data.objects, key=lambda o: o.name):
        if obj.type != "MESH":
            continue
        me = obj.data
        me.calc_loop_triangles()
        bmin = [1e9, 1e9, 1e9]
        bmax = [-1e9, -1e9, -1e9]
        for v in me.vertices:
            w = obj.matrix_world @ v.co
            for i in range(3):
                bmin[i] = min(bmin[i], w[i])
                bmax[i] = max(bmax[i], w[i])
                gmin[i] = min(gmin[i], w[i])
                gmax[i] = max(gmax[i], w[i])
        tris = len(me.loop_triangles)
        total_tris += tris
        data[obj.name] = {
            "verts": len(me.vertices),
            "tris": tris,
            "min": [round(x, 3) for x in bmin],
            "max": [round(x, 3) for x in bmax],
            "mats": [m.name for m in me.materials if m is not None],
        }
    return data, gmin, gmax, total_tris


def verify(reference_path, new_path, out_json=None):
    old, omin, omax, otris = snapshot_fbx(reference_path)
    new, nmin, nmax, ntris = snapshot_fbx(new_path)
    problems = []
    for name in sorted(set(old) | set(new)):
        if name not in new:
            problems.append("missing in new: " + name)
            continue
        if name not in old:
            problems.append("extra in new: " + name)
            continue
        a, b = old[name], new[name]
        if a["verts"] != b["verts"] or a["tris"] != b["tris"]:
            problems.append("topology differs %s: old %s/%s new %s/%s" % (name, a["verts"], a["tris"], b["verts"], b["tris"]))
        if a["mats"] != b["mats"]:
            problems.append("materials differ %s: old %s new %s" % (name, a["mats"], b["mats"]))
        dev = max(max(abs(a["min"][i] - b["min"][i]), abs(a["max"][i] - b["max"][i])) for i in range(3))
        if dev > 0.02:
            problems.append("bounds differ %s by %.3f: old %s %s new %s %s" % (name, dev, a["min"], a["max"], b["min"], b["max"]))
    summary = {
        "old_objects": len(old), "new_objects": len(new),
        "old_tris": otris, "new_tris": ntris,
        "old_bounds": [round(x, 3) for x in omin + omax],
        "new_bounds": [round(x, 3) for x in nmin + nmax],
        "problems": problems,
    }
    print("VERIFY", json.dumps(summary, indent=1))
    if out_json:
        with open(out_json, "w", encoding="utf-8") as f:
            json.dump({"summary": summary, "old": old, "new": new}, f, indent=1)
    if problems:
        print("VERIFY FAILED")
    else:
        print("VERIFY OK")


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if not argv:
        raise SystemExit("usage: ... -- <out.fbx> [--verify <reference.fbx>]")
    out_fbx = argv[0]
    ref = argv[argv.index("--verify") + 1] if "--verify" in argv else None
    out_json = argv[argv.index("--json") + 1] if "--json" in argv else None
    if "--from-fbx" in argv:
        src = argv[argv.index("--from-fbx") + 1]
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=src)

    strip_non_meshes()
    rebuild_uvs()
    export_fbx(out_fbx)
    if ref:
        verify(ref, out_fbx, out_json)


if __name__ == "__main__":
    main()
