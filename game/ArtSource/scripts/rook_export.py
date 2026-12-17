"""Export Rook's game mesh to FBX and GLB for Unity.

Run headless - the MCP code runner cannot call the FBX/glTF operators:

    blender -b rook_game.blend --python rook_export.py

Both files land in ``game/Assets/_Project/Art/Characters/Rook`` so Unity picks
them up on the next asset refresh.
"""

import os

import bpy

WORK = r"C:\My Projects\Chaos Doom\game\ArtSource\work"
OUT = r"C:\My Projects\Chaos Doom\game\Assets\_Project\Art\Characters\Rook"

bpy.ops.wm.open_mainfile(filepath=os.path.join(WORK, "rook_game.blend"))
os.makedirs(OUT, exist_ok=True)

# drop the full-resolution render copy and the studio rig
for ob in list(bpy.data.objects):
    if ob.name != "Rook_Game":
        bpy.data.objects.remove(ob, do_unlink=True)

game = bpy.data.objects.get("Rook_Game")
if game is None:
    raise RuntimeError("Rook_Game missing from rook_game.blend")
game.hide_render = False
game.hide_viewport = False
tris = sum(len(p.vertices) - 2 for p in game.data.polygons)
print("[export] %d faces, %d tris, %d materials"
      % (len(game.data.polygons), tris, len(game.data.materials)))

for ob in bpy.data.objects:
    ob.select_set(True)
bpy.context.view_layer.objects.active = game

bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

fbx = os.path.join(OUT, "Rook.fbx")
bpy.ops.export_scene.fbx(
    filepath=fbx,
    use_selection=False,
    object_types={'MESH'},
    apply_unit_scale=True,
    apply_scale_options='FBX_SCALE_NONE',
    axis_forward='-Z',
    axis_up='Y',
    mesh_smooth_type='FACE',
    use_mesh_modifiers=False,
    bake_space_transform=False,
    path_mode='COPY',
    embed_textures=True,
)
print("[export] wrote", fbx)

glb = os.path.join(OUT, "Rook.glb")
bpy.ops.export_scene.gltf(
    filepath=glb,
    export_format='GLB',
    use_selection=False,
    export_apply=True,
    export_yup=True,
)
print("[export] wrote", glb)
print("DONE")
