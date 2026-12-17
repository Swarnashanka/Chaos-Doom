"""Open the finished Rook in Blender's GUI, cleaned up for viewing.

Launched as:  blender.exe --python view_rook.py
Hides the pipeline source parts (they overlap the merged hero and z-fight in
the viewport), frames the 3/4 hero shot in the camera, switches the viewport
to Rendered shading and turns overlays off.
"""
import os
import sys

import bpy

sys.path.insert(0, r"C:\My Projects\Chaos Doom\game\ArtSource\scripts")
import hero_lib as H

WORK = r"C:\My Projects\Chaos Doom\game\ArtSource\work"
bpy.ops.wm.open_mainfile(filepath=os.path.join(WORK, "rook_hero.blend"))
sc = bpy.context.scene

KEEP = {"Rook", "Stage_Floor", "Stage_Back"}
for ob in bpy.data.objects:
    if ob.type == "MESH":
        show = ob.name in KEEP
        ob.hide_render = not show
        ob.hide_viewport = not show
        try:
            ob.hide_set(not show)
        except Exception:
            pass

H.camera(sc, target=(0.0, -0.05, 1.02), dist=4.5, azimuth=-30, elev=5, lens=72)
sc.render.resolution_x = 1000
sc.render.resolution_y = 1300
sc.render.resolution_percentage = 100


def _style():
    for win in bpy.context.window_manager.windows:
        for area in win.screen.areas:
            if area.type != 'VIEW_3D':
                continue
            for sp in area.spaces:
                if sp.type == 'VIEW_3D':
                    sp.shading.type = 'RENDERED'
                    sp.shading.use_scene_lights = True
                    sp.shading.use_scene_world = True
                    sp.overlay.show_overlays = False
                    sp.region_3d.view_perspective = 'CAMERA'
    return None


if bpy.context.screen is not None:
    _style()
else:
    bpy.app.timers.register(_style, first_interval=1.0)
