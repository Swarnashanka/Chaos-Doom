"""ROOK v5 - boolean-cut armour plates, readable face, corrected palette."""

import bpy
import bmesh
import math
import os
import sys
from mathutils import Vector, Euler

sys.path.insert(0, r"C:\My Projects\Chaos Doom\game\ArtSource\scripts")
import importlib
import hero_lib
importlib.reload(hero_lib)
import hero_lib as H

TMP = r"C:\Users\swarn\AppData\Local\Temp\opencode"
H.reset_scene()
scene = bpy.context.scene

# ------------------------------------------------------------------ anatomy
E = []
E += [
    ((0.0, 0.006, 1.905), (0.082, 0.098, 0.118)),
    ((0.0, 0.030, 1.930), (0.074, 0.076, 0.080)),
    ((0.0, -0.070, 1.930), (0.058, 0.028, 0.022)),
    ((0.0, -0.092, 1.898), (0.018, 0.030, 0.036)),
    ((0.0, -0.075, 1.856), (0.044, 0.040, 0.032)),
    ((0.0, -0.060, 1.818), (0.046, 0.046, 0.036)),
    ((0.0, 0.012, 1.726), (0.074, 0.076, 0.075)),
    ((0.0, 0.004, 1.800), (0.068, 0.070, 0.062)),
]
for s in (-1, 1):
    E += [
        ((s * 0.054, -0.056, 1.898), (0.030, 0.032, 0.030)),
        ((s * 0.062, -0.030, 1.838), (0.032, 0.038, 0.036)),
        ((s * 0.084, 0.000, 1.908), (0.013, 0.023, 0.034)),
    ]
E += [
    ((0.0, 0.024, 1.680), (0.130, 0.082, 0.062)),
    ((0.0, 0.000, 1.566), (0.192, 0.114, 0.080)),
    ((0.0, 0.002, 1.458), (0.184, 0.118, 0.122)),
    ((0.0, -0.066, 1.316), (0.082, 0.050, 0.114)),
    ((0.0, 0.000, 1.236), (0.152, 0.102, 0.080)),
    ((0.0, 0.004, 1.106), (0.164, 0.108, 0.106)),
]
for s in (-1, 1):
    E += [
        ((s * 0.082, -0.084, 1.502), (0.088, 0.054, 0.064)),
        ((s * 0.150, 0.012, 1.396), (0.058, 0.082, 0.112)),
        ((s * 0.118, -0.020, 1.274), (0.048, 0.062, 0.092)),
        ((s * 0.070, 0.060, 1.066), (0.084, 0.078, 0.090)),
    ]
for s in (-1, 1):
    E += [
        ((s * 0.230, 0.000, 1.594), (0.088, 0.092, 0.100)),
        ((s * 0.252, -0.002, 1.474), (0.070, 0.072, 0.092)),
        ((s * 0.268, -0.020, 1.424), (0.060, 0.062, 0.072)),
        ((s * 0.278, -0.004, 1.326), (0.056, 0.056, 0.056)),
        ((s * 0.288, -0.012, 1.214), (0.058, 0.060, 0.072)),
        ((s * 0.298, -0.022, 1.104), (0.046, 0.048, 0.058)),
    ]
for s in (-1, 1):
    E += [
        ((s * 0.104, 0.000, 0.962), (0.106, 0.110, 0.128)),
        ((s * 0.108, -0.008, 0.802), (0.098, 0.102, 0.142)),
        ((s * 0.110, -0.004, 0.642), (0.080, 0.086, 0.098)),
        ((s * 0.112, -0.006, 0.578), (0.072, 0.076, 0.072)),
        ((s * 0.114, 0.006, 0.470), (0.068, 0.074, 0.092)),
        ((s * 0.115, 0.020, 0.372), (0.060, 0.068, 0.098)),
        ((s * 0.115, 0.004, 0.230), (0.046, 0.050, 0.088)),
        ((s * 0.115, 0.004, 0.120), (0.042, 0.046, 0.054)),
    ]

body = H.metabody("Rook_Body", E, resolution=0.0085, threshold=0.6)
body = H.fuse([body], "Rook_Body", voxel=0.008, smooth_iters=7, smooth_factor=0.55, subdiv=0)
print("[rook] body", len(body.data.vertices), tuple(round(v, 3) for v in body.dimensions))

# ------------------------------------------------------------------- hands
hand_parts = []
for s in (-1, 1):
    hand_parts.append(H.ellipsoid((s * 0.300, -0.026, 1.040), (0.048, 0.036, 0.050), name="palm"))
    for dx, dy in ((-0.028, -0.012), (-0.009, -0.020), (0.011, -0.018), (0.029, -0.010)):
        hand_parts.append(H.capsule(
            (s * (0.300 + dx), -0.026 + dy, 1.012),
            (s * (0.300 + dx * 1.1), -0.030 + dy * 1.4, 0.952),
            0.014, 0.011, seg=12, name="finger"))
    hand_parts.append(H.capsule((s * 0.266, -0.058, 1.024), (s * 0.280, -0.086, 0.992),
                                0.016, 0.013, seg=12, name="thumb"))
hands = H.fuse(hand_parts, "Rook_Hands", voxel=0.005, smooth_iters=3, smooth_factor=0.4, subdiv=1)

feet_parts = []
for s in (-1, 1):
    feet_parts.append(H.ellipsoid((s * 0.115, -0.055, 0.062), (0.054, 0.104, 0.054), name="foot"))
    feet_parts.append(H.ellipsoid((s * 0.115, -0.135, 0.042), (0.048, 0.060, 0.034), name="toe"))
    feet_parts.append(H.ellipsoid((s * 0.115, 0.012, 0.064), (0.046, 0.050, 0.060), name="heel"))
feet = H.fuse(feet_parts, "Rook_Feet", voxel=0.006, smooth_iters=3, smooth_factor=0.4, subdiv=1)

# ----------------------------------------------------------------- materials
skin = H.mat_skin("Rook_Skin", tint=(0.47, 0.33, 0.26))
suit = H.mat_rubber("Rook_Suit", col=(0.058, 0.060, 0.066))
hairm = H.mat_hair("Rook_Hair", col=(0.052, 0.040, 0.032))
steel = H.mat_steel("Rook_Steel", col=(0.32, 0.335, 0.35), rough=0.30)
paint = H.mat_paint("Rook_Orange", base=(0.86, 0.31, 0.025), rough=0.44, grime=0.35)
paint_dark = H.mat_paint("Rook_OrangeDark", base=(0.42, 0.14, 0.030), rough=0.52, grime=0.4)
rubber = H.mat_rubber("Rook_Rubber", col=(0.020, 0.020, 0.023))
cyan = H.mat_emit("Rook_Cyan", (0.10, 0.85, 1.0), 1.1)
thruster = H.mat_emit("Rook_Thruster", (0.15, 0.90, 1.0), 7.0)

H.assign(body, suit)
body.data.materials.append(skin)
for f in body.data.polygons:
    c = f.center
    if c.z > 1.786 and abs(c.x) < 0.125:
        f.material_index = 1
    elif 1.740 < c.z <= 1.786 and abs(c.x) < 0.095:
        f.material_index = 1
H.assign(hands, suit)
H.assign(feet, suit)

# -------------------------------------------------------------- head dressing
hair_cap = H.dome((0.0, 0.022, 1.948), (0.089, 0.103, 0.088), cut=-0.12,
                  thickness=0.012, name="Rook_Hair")
H.assign(hair_cap, hairm)
# beard sits on the jaw, leaving mouth and lower lip clear
beard = H.dome((0.0, -0.036, 1.806), (0.084, 0.090, 0.074), cut=0.02,
               thickness=0.026, keep_below=True, name="Rook_Beard")
H.assign(beard, hairm)
for s in (-1, 1):
    burn = H.ellipsoid((s * 0.074, -0.008, 1.880), (0.019, 0.030, 0.052), name="sideburn")
    H.assign(burn, hairm)

# facial features: nose, lips, lids, brow and eyes
nose_bridge = H.plate((0.0, -0.096, 1.898), (0.026, 0.040, 0.070), bevel=0.010,
                      name="nose_bridge")
H.assign(nose_bridge, skin)
nose_tip = H.ellipsoid((0.0, -0.106, 1.874), (0.020, 0.024, 0.020), name="nose_tip")
H.assign(nose_tip, skin)
for s in (-1, 1):
    ala = H.ellipsoid((s * 0.017, -0.100, 1.872), (0.011, 0.014, 0.012), name="nostril")
    H.assign(ala, skin)
lip_u = H.ellipsoid((0.0, -0.098, 1.846), (0.026, 0.014, 0.008), name="lip_upper")
H.assign(lip_u, skin)
lip_l = H.ellipsoid((0.0, -0.096, 1.834), (0.024, 0.014, 0.009), name="lip_lower")
H.assign(lip_l, skin)

moust = H.ellipsoid((0.0, -0.099, 1.860), (0.033, 0.016, 0.010), name="moustache")
H.assign(moust, hairm)

eye_mat = bpy.data.materials.new("Rook_Eye")
eb = H._bsdf(eye_mat)
eb.inputs["Base Color"].default_value = (0.075, 0.062, 0.052, 1.0)
eb.inputs["Roughness"].default_value = 0.07
for s in (-1, 1):
    eye = H.ellipsoid((s * 0.035, -0.088, 1.918), (0.013, 0.011, 0.011), name="eye")
    H.assign(eye, eye_mat)
    lid = H.ellipsoid((s * 0.035, -0.086, 1.925), (0.017, 0.013, 0.009), name="lid")
    H.assign(lid, skin)
    brow = H.ellipsoid((s * 0.037, -0.092, 1.940), (0.031, 0.014, 0.011),
                       rot=(0, s * math.radians(10), 0), name="brow")
    H.assign(brow, hairm)

# ------------------------------------------------------------------- armour
parts = []

def P(name, box=None, sphere=None, grow=0.020, bevel=0.010, mat=paint):
    p = H.plate_chunk(body, name, box=box, sphere=sphere, grow=grow, bevel=bevel, mat=mat)
    if len(p.data.polygons) < 50:
        print("  !! plate thin/empty:", name, len(p.data.polygons))
    parts.append(p)

# torso cuirass and back
P("cuirass", box=((0.0, 0.004, 1.430), (0.395, 0.330, 0.330)), grow=0.024, mat=paint)
# collar ring
P("collar", sphere=((0.0, 0.008, 1.700), (0.118, 0.120, 0.062)), grow=0.012, mat=steel)
# pauldrons
for s in (-1, 1):
    P("pauldron", sphere=((s * 0.234, 0.000, 1.590), (0.132, 0.134, 0.126)),
      grow=0.018, bevel=0.012, mat=paint)
# upper arm cuffs
for s in (-1, 1):
    P("cuff", box=((s * 0.250, -0.010, 1.402), (0.190, 0.196, 0.110)), grow=0.014, mat=paint_dark)
# gauntlets
for s in (-1, 1):
    P("gauntlet", box=((s * 0.292, -0.015, 1.150), (0.170, 0.200, 0.240)), grow=0.016, mat=steel)
# belt
P("belt", box=((0.0, 0.000, 1.184), (0.412, 0.300, 0.064)), grow=0.016, mat=paint_dark)
# tassets
P("tassets", box=((0.0, -0.062, 1.090), (0.380, 0.220, 0.140)), grow=0.020, mat=paint)
# legs
for s in (-1, 1):
    P("thigh_plate", box=((s * 0.110, -0.012, 0.862), (0.250, 0.286, 0.336)), grow=0.020, mat=paint)
    P("knee_guard", box=((s * 0.112, -0.012, 0.586), (0.218, 0.240, 0.126)), grow=0.020, bevel=0.012, mat=steel)
    P("greave", box=((s * 0.115, 0.000, 0.332), (0.222, 0.262, 0.360)), grow=0.020, mat=paint)

# boots
for s in (-1, 1):
    sole = H.plate((s * 0.115, -0.062, 0.016), (0.150, 0.360, 0.032), bevel=0.012, name="sole")
    H.assign(sole, rubber); parts.append(sole)
    foot = H.plate((s * 0.115, -0.070, 0.076), (0.140, 0.318, 0.096), bevel=0.026,
                   segments=3, name="boot_foot")
    H.assign(foot, rubber); parts.append(foot)
    ankle = H.plate((s * 0.115, -0.016, 0.150), (0.126, 0.190, 0.140), bevel=0.028,
                    segments=3, name="boot_ankle")
    H.assign(ankle, rubber); parts.append(ankle)
    toe = H.dome((s * 0.115, -0.196, 0.078), (0.070, 0.082, 0.060), cut=-0.10,
                 thickness=0.016, name="toe_cap")
    H.assign(toe, steel); parts.append(toe)
    heel = H.plate((s * 0.115, 0.078, 0.042), (0.132, 0.090, 0.060), bevel=0.016, name="heel")
    H.assign(heel, rubber); parts.append(heel)
    bcu = H.ring((s * 0.115, -0.010, 0.212), 0.098, 0.044, name="boot_cuff")
    H.assign(bcu, paint_dark); parts.append(bcu)
    parts.extend(H.rivet_line((s * 0.164, -0.150, 0.086), (s * 0.164, 0.020, 0.086), 3, 0.011))

# sternum ridge, straps, buckle, rivets
ridge = H.plate((0.0, -0.176, 1.432), (0.056, 0.032, 0.276), bevel=0.010, name="ridge")
H.assign(ridge, steel); parts.append(ridge)
for s in (-1, 1):
    strap = H.plate((s * 0.120, -0.006, 1.618), (0.082, 0.176, 0.026),
                    rot=(0, s * math.radians(-13), 0), bevel=0.008, name="strap")
    H.assign(strap, paint_dark); parts.append(strap)
    parts.extend(H.rivet_line((s * 0.096, -0.178, 1.552), (s * 0.096, -0.178, 1.306), 5, 0.013))
buckle = H.plate((0.0, -0.158, 1.186), (0.092, 0.026, 0.078), bevel=0.014, name="buckle")
H.assign(buckle, steel); parts.append(buckle)

# ------------------------------------------------------------------ jetpack
frame = H.plate((0.0, 0.176, 1.420), (0.300, 0.055, 0.340), bevel=0.018, name="pack_frame")
H.assign(frame, steel); parts.append(frame)
for s in (-1, 1):
    tank = H.ring((s * 0.092, 0.218, 1.410), 0.062, 0.420, name="tank")
    H.assign(tank, paint_dark); parts.append(tank)
    cap = H.dome((s * 0.092, 0.218, 1.618), (0.062, 0.062, 0.054), cut=0.0,
                 thickness=0.012, name="tank_cap")
    H.assign(cap, steel); parts.append(cap)
    noz = H.ring((s * 0.092, 0.218, 1.176), 0.044, 0.080, name="nozzle")
    H.assign(noz, steel); parts.append(noz)
    glow = H.ring((s * 0.092, 0.218, 1.132), 0.032, 0.014, name="thruster")
    H.assign(glow, thruster); parts.append(glow)
    line = H.ring((s * 0.134, 0.164, 1.470), 0.011, 0.300,
                  rot=(math.radians(14), 0, 0), verts=10, name="fuel_line")
    H.assign(line, cyan); parts.append(line)

# ------------------------------------------------------------------- shield
sx = -1
rot = (0, sx * math.radians(14), math.radians(-5))
shield_frame = H.plate((sx * 0.336, -0.086, 1.190), (0.042, 0.470, 0.860),
                       rot=rot, bevel=0.026, segments=3, name="shield_frame")
H.assign(shield_frame, steel); parts.append(shield_frame)
shield_face = H.plate((sx * 0.356, -0.086, 1.190), (0.018, 0.372, 0.690),
                      rot=rot, bevel=0.018, segments=2, name="shield_face")
H.assign(shield_face, cyan); parts.append(shield_face)
for sgn in (-1, 1):
    edge = H.plate((sx * 0.350, -0.086 + sgn * 0.196, 1.190), (0.034, 0.060, 0.806),
                   rot=rot, bevel=0.012, name="shield_edge")
    H.assign(edge, paint); parts.append(edge)
    brace = H.plate((sx * 0.348, -0.086, 1.190 + sgn * 0.232), (0.036, 0.452, 0.056),
                    rot=rot, bevel=0.010, name="shield_brace")
    H.assign(brace, steel); parts.append(brace)
    hook = H.plate((sx * 0.300, -0.086 + sgn * 0.070, 1.190), (0.050, 0.040, 0.060),
                   rot=rot, bevel=0.008, name="shield_hook")
    H.assign(hook, steel); parts.append(hook)

# ---------------------------------------------------------- hammer on his back
shaft_mat = H.mat_steel("Rook_Shaft", col=(0.19, 0.14, 0.09), rough=0.62)
shaft = H.ring((-0.10, 0.300, 1.360), 0.024, 0.980,
               rot=(math.radians(-18), math.radians(-24), 0), verts=16, name="hammer_shaft")
H.assign(shaft, shaft_mat); parts.append(shaft)
hhead = H.plate((-0.26, 0.352, 1.742), (0.118, 0.250, 0.156),
                rot=(0, math.radians(-20), math.radians(-18)), bevel=0.020, name="hammer_head")
H.assign(hhead, steel); parts.append(hhead)
hband = H.plate((-0.26, 0.352, 1.742), (0.126, 0.076, 0.164),
                rot=(0, math.radians(-20), math.radians(-18)), bevel=0.014, name="hammer_band")
H.assign(hband, paint); parts.append(hband)

armour = H.join_objects(parts)
armour.name = "Rook_Armour"
print("[rook] armour", len(armour.data.vertices))

# ------------------------------------------------------------------ staging
H.ground_and_backdrop(scene, height=2.0)
H.studio(scene, centre=(0.0, 0.0, 1.12), key=360)
cam = H.camera(scene, target=(0.0, 0.0, 1.06), dist=5.0, azimuth=-32, elev=4, lens=72)
H.render(os.path.join(TMP, "rook_v5_hero.png"), res=(820, 1120), samples=40, exposure=-0.2)

cam2 = H.camera(scene, target=(0.0, 0.0, 1.06), dist=5.2, azimuth=0, elev=0, lens=70)
cam2.data.type = 'ORTHO'; cam2.data.ortho_scale = 2.25
H.render(os.path.join(TMP, "rook_v5_front.png"), res=(620, 880), samples=28, exposure=-0.2)

cam3 = H.camera(scene, target=(0.0, 0.0, 1.80), dist=1.35, azimuth=-18, elev=2, lens=85)
cam3.data.type = 'PERSP'
H.render(os.path.join(TMP, "rook_v5_face.png"), res=(620, 760), samples=36, exposure=-0.1)
print("DONE")
