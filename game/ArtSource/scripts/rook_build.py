"""ROOK stage 1 (final): body, real rig, relaxed stance, materials, eyes.

Replaces the rig-free ``rook_mh.py`` pass.  Two reasons the body is built with
the MakeHuman rig instead of hand-rotating vertices:

* the default rig ships proper skin weights, so dropping the arms out of the
  A-pose keeps the armpit closed - a hand-rolled falloff produces a flying
  squirrel membrane across the chest;
* the pose is baked into the mesh before any armour is cut, so every plate is
  fitted to the pose the hero will actually stand in.

Saves ``work/rook_body.blend``.
"""

import json
import os
import sys

import bpy
from mathutils import Matrix, Vector

SCRIPT_DIR = r"C:\My Projects\Chaos Doom\game\ArtSource\scripts"
sys.path.insert(0, SCRIPT_DIR)
import importlib

import hero_lib
importlib.reload(hero_lib)
import hero_lib as H
import rook_body_stage
importlib.reload(rook_body_stage)
import rook_body_stage as S
import rook_pose_lib as PL
importlib.reload(PL)

TMP = r"C:\Users\swarn\AppData\Local\Temp\opencode"
WORK = r"C:\My Projects\Chaos Doom\game\ArtSource\work"
os.makedirs(WORK, exist_ok=True)

H.reset_scene()
scene = bpy.context.scene

# ------------------------------------------------------------------ body + rig
body, eye_data = S.create_body()
origin_before = body.matrix_world.copy()

rig = S.HS.add_builtin_rig(body, "default", import_weights=True)
if rig is None:
    raise RuntimeError("MPFB refused to rig the basemesh")
print("[rig]", rig.name, "bones", len(rig.data.bones))
origin_after = body.matrix_world.copy()
print("[rig] body origin", tuple(round(v, 4) for v in origin_after.translation),
      "was", tuple(round(v, 4) for v in origin_before.translation))

bones = [b.name for b in rig.data.bones]
print("[rig] arm bones:", [b for b in bones if "arm" in b or "shoulder" in b
                           or "clavicle" in b or "hand" in b])

# ---------------------------------------------------------------- pose
# The first pass left both arms hanging open at the sides.  That was fine for
# fitting the cuirass, but the mallet stood on the floor beside an open hand
# and the shield hung off a loose forearm: neither weapon was actually held.
# Now both elbows are bent, the forearms carry the grip forward, and the finger
# bones close into fists around the shafts.  A gripped shaft runs parallel to
# the knuckle row (not along the fingers), so `roll_to` turns each wrist until
# the knuckles face the handle before the fingers curl.
PoseSpec = {
    "L": {
        # mallet carried upright at the left side, head up by the shoulder
        "upper": (0.06, -0.03, -0.998),
        "lower": (0.16, -0.980, -0.050),
        "hand": (0.14, -0.985, -0.040),
        "rod": (0.0, 0.0, -1.0),
        # radius of the leather grip the fist closes on (36 mm haft + wraps)
        "radius": 0.020,
    },
    "R": {
        # shield fist in front of the right flank, palm facing the slab, so
        # the shield turns ~20 degrees out from square-on as a guard should
        "upper": (-0.28, -0.08, -0.957),
        "lower": (0.34, -0.935, -0.070),
        "hand": (0.34, -0.935, -0.060),
        "rod": (0.0, 0.0, 1.0),
        # shield handle bar radius
        "radius": 0.015,
    },
}

for side in ("L", "R"):
    spec = PoseSpec[side]
    deg_u = PL.aim(rig, "upperarm01." + side, spec["upper"])
    deg_l = PL.aim(rig, "lowerarm01." + side, spec["lower"])
    deg_h = PL.aim(rig, "wrist." + side, spec["hand"])
    print("[rig] %s arm upper %.0f lower %.0f hand %.0f deg"
          % (side, deg_u, deg_l, deg_h))

# measured joint positions and the handle axis through each closed fist;
# rook_armour.py fits the sleeves and mounts the weapons from this file
pose_out = {}
for side in ("L", "R"):
    d = {
        "upperarm01": list(PL.bpos(rig, "upperarm01." + side)),
        "shoulder": list(PL.bpos(rig, "upperarm02." + side)),
        "elbow": list(PL.bpos(rig, "lowerarm01." + side)),
        "wrist": list(PL.bpos(rig, "wrist." + side)),
    }
    sspec = PoseSpec[side]
    d.update(PL.grip_hand(rig, side, sspec["rod"], sspec["radius"]))
    pose_out[side] = d
    print("[rig] %s grip (%.3f, %.3f, %.3f) axis (%.2f, %.2f, %.2f) palm (%.2f, %.2f, %.2f) r %.3f curl %.2f"
          % (side, *d["grip"], *d["axis"], *d["palm"], d["radius"], d["curl"]))
with open(os.path.join(WORK, "rook_pose.json"), "w") as fh:
    json.dump(pose_out, fh, indent=1)
print("[rig] wrote rook_pose.json")

# ---------------------------------------------------------------- bake
S.bake_body(body)
for arm in [o for o in bpy.data.objects if o.type == 'ARMATURE']:
    bpy.data.objects.remove(arm, do_unlink=True)
body.parent = None
S.strip_groups(body)
S.refine_head(body, cuts=2)

# eye centres were measured before rigging; correct for any object shift
shift = body.matrix_world.translation - origin_before.translation
print("[rig] world shift", tuple(round(v, 4) for v in shift))
eye_data = [(label, centre + shift, radius) for label, centre, radius in eye_data]

# ---------------------------------------------------------------- materials
skin = S.make_skin()
body.data.materials.clear()
body.data.materials.append(skin)
S.build_eyes(eye_data)

vs = [v.co for v in body.data.vertices]
print("[p] height %.3f" % max(c.z for c in vs))
for z in (1.62, 1.48, 1.32, 1.16, 1.00):
    pts = [c for c in vs if abs(c.z - z) < 0.012]
    if pts:
        print("[p] z=%.2f x %+.3f..%+.3f y %+.3f..%+.3f" %
              (z, min(c.x for c in pts), max(c.x for c in pts),
               min(c.y for c in pts), max(c.y for c in pts)))

# ------------------------------------------------------------------ preview
H.ground_and_backdrop(scene, height=2.0)
H.studio(scene, centre=(0.0, 0.0, 1.05), key=240)
H.camera(scene, target=(0.0, 0.0, 1.00), dist=4.6, azimuth=6, elev=3, lens=72)
H.render(os.path.join(TMP, "pose_rig.png"), res=(580, 820), samples=28,
         exposure=-0.2)

for ob in list(bpy.data.objects):
    if ob.type in {'LIGHT', 'CAMERA'} or ob.name.startswith("Stage_"):
        bpy.data.objects.remove(ob, do_unlink=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(WORK, "rook_body.blend"))
print("DONE", os.path.join(WORK, "rook_body.blend"))
