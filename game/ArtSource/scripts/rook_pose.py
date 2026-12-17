"""ROOK stage 2c: put the body into a relaxed stance with the MPFB rig.

Rotating vertices around a shoulder joint by hand webs the armpit into a
flying-squirrel membrane, because the falloff is not a real skin weight. The
MakeHuman default rig ships proper weights, so pose the bones and bake the
armature deformation instead.
"""

import bpy
import os
import sys
from mathutils import Vector, Matrix

sys.path.insert(0, r"C:\My Projects\Chaos Doom\game\ArtSource\scripts")
import importlib
import hero_lib
importlib.reload(hero_lib)
import hero_lib as H

P = "bl_ext.blender_org.mpfb"
HS = sys.modules[P + ".services.humanservice"].HumanService

WORK = r"C:\My Projects\Chaos Doom\game\ArtSource\work"
bpy.ops.wm.open_mainfile(filepath=os.path.join(WORK, "rook_face.blend"))
scene = bpy.context.scene
body = bpy.data.objects["Rook_Body"]

rig = HS.add_builtin_rig(body, "default", import_weights=True)
print("[rig] armature", rig.name if rig else None, "bones", len(rig.data.bones) if rig else 0)
if rig is None:
    raise RuntimeError("no rig")

arms = [b.name for b in rig.data.bones if "arm" in b.name.lower() or "shoulder" in b.name.lower()]
print("[rig] arm bones", arms)


def drop_arm(side):
    """Point the upper arm straight down, keeping the elbow straight."""
    name = None
    for candidate in ("upperarm01." + side, "upperarm." + side, "upper_arm." + side):
        if candidate in rig.pose.bones:
            name = candidate
            break
    if name is None:
        print("[rig] no upper arm bone for", side, "available:", list(rig.pose.bones.keys())[:20])
        return False
    pb = rig.pose.bones[name]
    mw = rig.matrix_world
    head = mw @ pb.head
    cur = (mw @ pb.tail - head).normalized()
    target = Vector((0.115 if side == "L" else -0.115, -0.02, -0.993)).normalized()
    q = cur.rotation_difference(target)
    rot = (Matrix.Translation(head) @ q.to_matrix().to_4x4()
           @ Matrix.Translation(-head))
    pb.matrix = mw.inverted() @ rot @ mw @ pb.matrix
    bpy.context.view_layer.update()
    print("[rig] %s %s -> %s (%.1f deg)" % (name, tuple(round(c, 2) for c in cur),
                                            tuple(round(c, 2) for c in target),
                                            q.angle * 57.2958))
    return True


drop_arm("L")
drop_arm("R")

# a small elbow bend reads far less mannequin than a dead-straight arm
for side in ("L", "R"):
    for candidate in ("lowerarm01." + side, "lowerarm." + side, "forearm." + side):
        if candidate in rig.pose.bones:
            pb = rig.pose.bones[candidate]
            mw = rig.matrix_world
            head = mw @ pb.head
            cur = (mw @ pb.tail - head).normalized()
            # bend forward around the world X axis
            q = cur.rotation_difference(
                (cur + Vector((0.0, -0.16, 0.04))).normalized())
            rot = (Matrix.Translation(head) @ q.to_matrix().to_4x4()
                   @ Matrix.Translation(-head))
            pb.matrix = mw.inverted() @ rot @ mw @ pb.matrix
            bpy.context.view_layer.update()
            print("[rig] elbow", candidate, round(q.angle * 57.2958, 1), "deg")
            break

# ---------------------------------------------------------------- bake pose
dg = bpy.context.evaluated_depsgraph_get()
baked = bpy.data.meshes.new_from_object(body.evaluated_get(dg), depsgraph=dg,
                                        preserve_all_data_layers=True)
old = body.data
body.modifiers.clear()
body.data = baked
bpy.data.meshes.remove(old)
baked.name = "Rook_BodyMesh"
for f in baked.polygons:
    f.use_smooth = True
print("[rig] baked verts", len(baked.vertices))

# the head shells were built on the unposed head; the head does not move, but
# they still need the same bake so the merge sees final coordinates
for name in ("Rook_Beard", "Rook_Moustache", "Rook_Brow_L", "Rook_Brow_R",
             "Eye_L", "Eye_R", "Iris_L", "Iris_R", "Pupil_L", "Pupil_R"):
    ob = bpy.data.objects.get(name)
    if ob is None:
        continue
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg), depsgraph=dg)
    ob.modifiers.clear()
    oldm = ob.data
    ob.data = me
    bpy.data.meshes.remove(oldm)

bpy.data.objects.remove(rig, do_unlink=True)
for arm in [o for o in bpy.data.objects if o.type == 'ARMATURE']:
    bpy.data.objects.remove(arm, do_unlink=True)

# drop the now-meaningless rig vertex groups so they do not confuse exports
for g in list(body.vertex_groups):
    body.vertex_groups.remove(g)

vs = [v.co for v in body.data.vertices]
for z in (1.55, 1.40, 1.20, 1.00, 0.85):
    pts = [c for c in vs if abs(c.z - z) < 0.012]
    if pts:
        print("[p] z=%.2f x %+.3f..%+.3f n=%d" % (z, min(c.x for c in pts),
                                                  max(c.x for c in pts), len(pts)))

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(WORK, "rook_posed.blend"))
print("DONE")
