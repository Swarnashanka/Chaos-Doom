"""ROOK v7 — slab armour with real seams, shield-arm, mallet, game-ready export.

Design brief (docs/03 Hero Designs, Rook "The Last Wall"):
  broad weathered man, slab-like orange exo-rig, right arm ends in a hydraulic
  shield, left carries a demolition mallet, armour patched with road signs and
  bridge bolts, silhouette of a walking doorway: wide shoulders, short neck.
"""

import bpy
import bmesh
import math
import os
import sys
from mathutils import Vector

sys.path.insert(0, r"C:\My Projects\Chaos Doom\game\ArtSource\scripts")
import importlib
import hero_lib
importlib.reload(hero_lib)
import hero_lib as H

TMP = r"C:\Users\swarn\AppData\Local\Temp\opencode"
OUT = r"C:\My Projects\Chaos Doom\game\Assets\_Project\Art\Characters\Rook"
TARGET_TRIS = 52000

H.reset_scene()
scene = bpy.context.scene

# ------------------------------------------------------------------ anatomy
E = []
# head + skull + brow + nose + jaw
E += [
    ((0.0, 0.006, 1.900), (0.082, 0.098, 0.114)),
    ((0.0, 0.028, 1.924), (0.074, 0.076, 0.082)),
    ((0.0, -0.070, 1.926), (0.056, 0.026, 0.020)),
    ((0.0, -0.090, 1.900), (0.019, 0.030, 0.040)),
    ((0.0, -0.074, 1.858), (0.044, 0.038, 0.032)),
    ((0.0, -0.062, 1.820), (0.046, 0.046, 0.036)),
]
# cheeks and jaw corners
for s in (-1, 1):
    E += [
        ((s * 0.056, -0.052, 1.894), (0.030, 0.034, 0.030)),
        ((s * 0.066, -0.020, 1.844), (0.032, 0.040, 0.038)),
        ((s * 0.086, 0.004, 1.906), (0.012, 0.024, 0.036)),
    ]
# short thick neck + trapezius (walking-doorway silhouette)
E += [
    ((0.0, 0.014, 1.760), (0.086, 0.088, 0.058)),
    ((0.0, 0.022, 1.676), (0.166, 0.090, 0.070)),
    ((0.0, 0.000, 1.570), (0.198, 0.116, 0.082)),
    ((0.0, 0.002, 1.458), (0.186, 0.120, 0.124)),
    ((0.0, -0.066, 1.316), (0.084, 0.052, 0.116)),
    ((0.0, 0.000, 1.236), (0.152, 0.104, 0.082)),
    ((0.0, 0.004, 1.106), (0.166, 0.110, 0.108)),
]
# pectorals and abdominals mass
for s in (-1, 1):
    E += [
        ((s * 0.084, -0.086, 1.500), (0.090, 0.056, 0.066)),
        ((s * 0.152, 0.010, 1.396), (0.058, 0.084, 0.114)),
        ((s * 0.120, -0.020, 1.276), (0.048, 0.064, 0.094)),
        ((s * 0.072, 0.060, 1.066), (0.086, 0.080, 0.092)),
    ]
# arms
for s in (-1, 1):
    E += [
        ((s * 0.238, 0.000, 1.596), (0.092, 0.094, 0.102)),
        ((s * 0.262, -0.002, 1.474), (0.072, 0.074, 0.094)),
        ((s * 0.278, -0.020, 1.424), (0.062, 0.064, 0.074)),
        ((s * 0.288, -0.004, 1.326), (0.058, 0.058, 0.058)),
        ((s * 0.296, -0.012, 1.214), (0.060, 0.062, 0.074)),
        ((s * 0.304, -0.022, 1.104), (0.048, 0.050, 0.060)),
    ]
# legs (wide stance, heavy)
for s in (-1, 1):
    E += [
        ((s * 0.106, 0.000, 0.962), (0.108, 0.112, 0.130)),
        ((s * 0.110, -0.008, 0.802), (0.100, 0.104, 0.144)),
        ((s * 0.112, -0.004, 0.642), (0.082, 0.088, 0.100)),
        ((s * 0.114, -0.006, 0.578), (0.074, 0.078, 0.074)),
        ((s * 0.116, 0.006, 0.470), (0.070, 0.076, 0.094)),
        ((s * 0.117, 0.020, 0.372), (0.062, 0.070, 0.100)),
        ((s * 0.117, 0.004, 0.230), (0.048, 0.052, 0.090)),
        ((s * 0.117, 0.004, 0.120), (0.044, 0.048, 0.056)),
    ]

body = H.metabody("Rook_Body", E, resolution=0.0085, threshold=0.6)
body = H.fuse([body], "Rook_Body", voxel=0.008, smooth_iters=7, smooth_factor=0.55, subdiv=0)
print("[rook] body", len(body.data.vertices), tuple(round(v, 3) for v in body.dimensions))

# ------------------------------------------------------------------- hands
hand_parts = []
# LEFT hand only: the right forearm terminates in the shield housing
s = 1
hand_parts.append(H.ellipsoid((s * 0.308, -0.028, 1.040), (0.050, 0.038, 0.052), name="palm"))
for dx, dy in ((-0.028, -0.012), (-0.009, -0.020), (0.011, -0.018), (0.029, -0.010)):
    hand_parts.append(H.capsule(
        (s * (0.308 + dx), -0.028 + dy, 1.012),
        (s * (0.308 + dx * 1.1), -0.032 + dy * 1.4, 0.954),
        0.015, 0.012, seg=12, name="finger"))
hand_parts.append(H.capsule((s * 0.274, -0.060, 1.024), (s * 0.288, -0.088, 0.992),
                            0.017, 0.014, seg=12, name="thumb"))
hands = H.fuse(hand_parts, "Rook_Hands", voxel=0.005, smooth_iters=3, smooth_factor=0.4, subdiv=1)

feet_parts = []
for s in (-1, 1):
    feet_parts.append(H.ellipsoid((s * 0.117, -0.055, 0.062), (0.056, 0.106, 0.056), name="foot"))
    feet_parts.append(H.ellipsoid((s * 0.117, -0.135, 0.042), (0.050, 0.062, 0.036), name="toe"))
    feet_parts.append(H.ellipsoid((s * 0.117, 0.012, 0.064), (0.048, 0.052, 0.062), name="heel"))
feet = H.fuse(feet_parts, "Rook_Feet", voxel=0.006, smooth_iters=3, smooth_factor=0.4, subdiv=1)

# ----------------------------------------------------------------- materials
skin = H.mat_skin("Rook_Skin", tint=(0.47, 0.33, 0.26))
suit = H.mat_rubber("Rook_Suit", col=(0.045, 0.047, 0.052))
hairm = H.mat_hair("Rook_Hair", col=(0.048, 0.037, 0.030))
steel = H.mat_steel("Rook_Steel", col=(0.30, 0.315, 0.335), rough=0.32)
paint = H.mat_paint("Rook_Orange", base=(0.87, 0.32, 0.026), rough=0.42, grime=0.30)
paint_dark = H.mat_paint("Rook_OrangeDark", base=(0.38, 0.125, 0.028), rough=0.52, grime=0.36)
sign = H.mat_paint("Rook_Sign", base=(0.62, 0.58, 0.44), rough=0.55, grime=0.45)
rubber = H.mat_rubber("Rook_Rubber", col=(0.020, 0.020, 0.023))
cyan = H.mat_emit("Rook_Cyan", (0.10, 0.85, 1.0), 1.15)
thruster = H.mat_emit("Rook_Thruster", (0.15, 0.90, 1.0), 7.0)
hydraulic = H.mat_steel("Rook_Hydraulic", col=(0.44, 0.42, 0.36), rough=0.22)

H.assign(body, suit)
body.data.materials.append(skin)
for f in body.data.polygons:
    c = f.center
    if c.z > 1.782 and abs(c.x) < 0.128:
        f.material_index = 1
    elif 1.735 < c.z <= 1.782 and abs(c.x) < 0.098:
        f.material_index = 1
H.assign(hands, suit)
H.assign(feet, suit)

# -------------------------------------------------------------- head dressing
hair_cap = H.dome((0.0, 0.014, 1.944), (0.091, 0.105, 0.092), cut=-0.16,
                  thickness=0.014, name="Rook_Hair")
H.assign(hair_cap, hairm)
hair_back = H.ellipsoid((0.0, 0.056, 1.912), (0.082, 0.070, 0.076), name="hair_back")
H.assign(hair_back, hairm)
for s in (-1, 1):
    burn = H.ellipsoid((s * 0.076, -0.006, 1.878), (0.020, 0.030, 0.054), name="sideburn")
    H.assign(burn, hairm)

# jawline beard: chin block + two swept jaw pieces, mouth left clear
beard_parts = [
    H.ellipsoid((0.0, -0.084, 1.796), (0.042, 0.040, 0.042), name="beard_chin"),
    H.ellipsoid((0.0, -0.070, 1.774), (0.034, 0.034, 0.030), name="beard_point"),
]
for s in (-1, 1):
    beard_parts.append(H.capsule((s * 0.026, -0.096, 1.802), (s * 0.070, -0.040, 1.846),
                                 0.024, 0.020, seg=14, name="beard_jaw"))
beard = H.fuse(beard_parts, "Rook_Beard", voxel=0.006, smooth_iters=4, smooth_factor=0.5, subdiv=1)
H.assign(beard, hairm)

moust = H.ellipsoid((0.0, -0.100, 1.856), (0.034, 0.017, 0.011), name="moustache")
H.assign(moust, hairm)
for s in (-1, 1):
    cheek = H.ellipsoid((s * 0.042, -0.086, 1.806), (0.026, 0.024, 0.032), name="beard_cheek")
    H.assign(cheek, hairm)

# nose and lips
nose_bridge = H.plate((0.0, -0.096, 1.898), (0.026, 0.042, 0.072), bevel=0.010, name="nose_bridge")
H.assign(nose_bridge, skin)
nose_tip = H.ellipsoid((0.0, -0.108, 1.872), (0.020, 0.024, 0.020), name="nose_tip")
H.assign(nose_tip, skin)
for s in (-1, 1):
    ala = H.ellipsoid((s * 0.018, -0.101, 1.870), (0.011, 0.015, 0.012), name="nostril")
    H.assign(ala, skin)
lip_u = H.ellipsoid((0.0, -0.098, 1.842), (0.025, 0.013, 0.007), name="lip_upper")
H.assign(lip_u, skin)
lip_l = H.ellipsoid((0.0, -0.096, 1.832), (0.023, 0.013, 0.008), name="lip_lower")
H.assign(lip_l, skin)

eye_mat = bpy.data.materials.new("Rook_Eye")
eb = H._bsdf(eye_mat)
eb.inputs["Base Color"].default_value = (0.070, 0.058, 0.048, 1.0)
eb.inputs["Roughness"].default_value = 0.08
for s in (-1, 1):
    eye = H.ellipsoid((s * 0.036, -0.086, 1.916), (0.013, 0.011, 0.011), name="eye")
    H.assign(eye, eye_mat)
    lid = H.ellipsoid((s * 0.036, -0.084, 1.924), (0.018, 0.014, 0.010), name="lid")
    H.assign(lid, skin)
    brow = H.ellipsoid((s * 0.038, -0.090, 1.938), (0.032, 0.015, 0.012),
                       rot=(0, s * math.radians(12), 0), name="brow")
    H.assign(brow, hairm)

# ------------------------------------------------------------------- armour
parts = []


def P(name, box=None, sphere=None, grow=0.014, bevel=0.008, mat=paint, shrink=0.90):
    p = H.plate_chunk(body, name, box=box, sphere=sphere, grow=grow,
                      bevel=bevel, mat=mat, shrink=shrink)
    if len(p.data.polygons) < 40:
        print("  !! plate thin/empty:", name, len(p.data.polygons))
    parts.append(p)
    return p


# --- torso: separate chest, side and back slabs so seams read
P("chest_plate", box=((0.0, -0.020, 1.478), (0.336, 0.300, 0.250)), grow=0.020,
  bevel=0.012, mat=paint, shrink=0.90)
P("collar_ring", sphere=((0.0, 0.006, 1.686), (0.126, 0.128, 0.070)), grow=0.010,
  bevel=0.008, mat=steel, shrink=0.96)
for s in (-1, 1):
    P("flank", box=((s * 0.150, 0.006, 1.412), (0.150, 0.290, 0.290)), grow=0.018,
      bevel=0.010, mat=paint_dark, shrink=0.86)
P("abdomen", box=((0.0, -0.030, 1.300), (0.290, 0.270, 0.170)), grow=0.018,
  bevel=0.010, mat=paint, shrink=0.90)
P("belt", box=((0.0, 0.000, 1.196), (0.404, 0.298, 0.070)), grow=0.014,
  bevel=0.008, mat=paint_dark, shrink=0.94)
P("tassets", box=((0.0, -0.058, 1.098), (0.372, 0.226, 0.146)), grow=0.018,
  bevel=0.010, mat=paint, shrink=0.88)

# --- shoulders: oversized pauldrons give the doorway silhouette
for s in (-1, 1):
    P("pauldron", sphere=((s * 0.246, 0.000, 1.596), (0.142, 0.146, 0.140)),
      grow=0.018, bevel=0.014, mat=paint, shrink=0.94)
    P("pauldron_lip", sphere=((s * 0.252, -0.002, 1.512), (0.132, 0.136, 0.062)),
      grow=0.014, bevel=0.010, mat=paint_dark, shrink=0.94)
    P("cuff", box=((s * 0.268, -0.010, 1.402), (0.176, 0.190, 0.116)), grow=0.012,
      bevel=0.008, mat=paint_dark, shrink=0.86)
    P("bicep_plate", box=((s * 0.292, -0.008, 1.286), (0.160, 0.180, 0.150)), grow=0.014,
      bevel=0.008, mat=paint, shrink=0.84)

# --- legs: thigh / knee / greave with dark gaps
for s in (-1, 1):
    P("thigh_plate", box=((s * 0.112, -0.012, 0.868), (0.242, 0.278, 0.318)), grow=0.018,
      bevel=0.010, mat=paint, shrink=0.88)
    P("knee_guard", box=((s * 0.114, -0.014, 0.588), (0.212, 0.234, 0.122)), grow=0.020,
      bevel=0.012, mat=steel, shrink=0.88)
    P("greave", box=((s * 0.117, 0.000, 0.334), (0.216, 0.258, 0.352)), grow=0.018,
      bevel=0.010, mat=paint, shrink=0.88)
    P("knee_lip", box=((s * 0.114, -0.014, 0.660), (0.196, 0.216, 0.048)), grow=0.014,
      bevel=0.008, mat=paint_dark, shrink=0.84)

# --- sternum ridge, straps, buckle, rivets, road-sign patches
ridge = H.plate((0.0, -0.180, 1.462), (0.058, 0.034, 0.250), bevel=0.010, name="ridge")
H.assign(ridge, steel); parts.append(ridge)
for s in (-1, 1):
    strap = H.plate((s * 0.122, -0.006, 1.622), (0.078, 0.172, 0.024),
                    rot=(0, s * math.radians(-13), 0), bevel=0.008, name="strap")
    H.assign(strap, paint_dark); parts.append(strap)
    parts.extend(H.rivet_line((s * 0.098, -0.184, 1.554), (s * 0.098, -0.184, 1.312), 5, 0.013))
buckle = H.plate((0.0, -0.162, 1.198), (0.094, 0.028, 0.080), bevel=0.014, name="buckle")
H.assign(buckle, steel); parts.append(buckle)

# road-sign patches bolted on to the chest and tassets
patch = H.plate((-0.128, -0.176, 1.512), (0.132, 0.020, 0.098), bevel=0.006,
                rot=(0, 0, math.radians(6)), name="sign_patch")
H.assign(patch, sign); parts.append(patch)
for dx, dz in ((-0.050, 0.036), (0.050, 0.036), (-0.050, -0.036), (0.050, -0.036)):
    parts.append(H.rivet((-0.128 + dx, -0.186, 1.512 + dz), 0.008))
patch2 = H.plate((0.086, -0.190, 1.086), (0.118, 0.018, 0.076), bevel=0.006,
                 rot=(math.radians(-8), 0, 0), name="sign_patch2")
H.assign(patch2, sign); parts.append(patch2)

# ------------------------------------------------------------------ jetpack
frame = H.plate((0.0, 0.180, 1.428), (0.286, 0.052, 0.330), bevel=0.016, name="pack_frame")
H.assign(frame, steel); parts.append(frame)
for s in (-1, 1):
    tank = H.ring((s * 0.094, 0.220, 1.412), 0.060, 0.408, name="tank")
    H.assign(tank, paint_dark); parts.append(tank)
    cap = H.dome((s * 0.094, 0.220, 1.612), (0.060, 0.060, 0.052), cut=0.0,
                 thickness=0.012, name="tank_cap")
    H.assign(cap, steel); parts.append(cap)
    noz = H.ring((s * 0.094, 0.220, 1.186), 0.042, 0.076, name="nozzle")
    H.assign(noz, steel); parts.append(noz)
    glow = H.ring((s * 0.094, 0.220, 1.144), 0.030, 0.014, name="thruster")
    H.assign(glow, thruster); parts.append(glow)
    line = H.ring((s * 0.136, 0.166, 1.470), 0.010, 0.290,
                  rot=(math.radians(14), 0, 0), verts=10, name="fuel_line")
    H.assign(line, cyan); parts.append(line)

# ------------------------------------------------- shield replaces right arm
# The brief: "his right arm ends in a hydraulic shield". Right side is -X.
sx = -1
tilt = math.radians(-7)
yaw = math.radians(-10)
rot = (0.0, tilt, yaw)

# hydraulic mount linking the elbow to the shield hub
mount = H.ring((sx * 0.290, -0.020, 1.130), 0.052, 0.300,
               rot=(0, math.radians(90), 0), verts=20, name="shield_mount")
H.assign(mount, hydraulic); parts.append(mount)
piston = H.ring((sx * 0.312, -0.052, 1.020), 0.020, 0.260,
                rot=(math.radians(24), 0, 0), verts=14, name="shield_piston")
H.assign(piston, hydraulic); parts.append(piston)

# shield slab: tall, narrow, slab-like doorway
shear_c = (sx * 0.352, -0.104, 1.150)
shield_frame = H.plate(shear_c, (0.052, 0.430, 0.960), rot=rot, bevel=0.024,
                       segments=3, name="shield_frame")
H.assign(shield_frame, paint); parts.append(shield_frame)
shield_face = H.plate((sx * 0.372, -0.104, 1.150), (0.020, 0.330, 0.760), rot=rot,
                      bevel=0.016, segments=2, name="shield_face")
H.assign(shield_face, cyan); parts.append(shield_face)
# hardened lip and two cross braces
for sgn in (-1, 1):
    brace = H.plate((sx * 0.368, -0.104, 1.150 + sgn * 0.290), (0.042, 0.418, 0.060),
                    rot=rot, bevel=0.010, name="shield_brace")
    H.assign(brace, steel); parts.append(brace)
    rail = H.plate((sx * 0.366, -0.104 + sgn * 0.182, 1.150), (0.040, 0.058, 0.912),
                   rot=rot, bevel=0.010, name="shield_rail")
    H.assign(rail, steel); parts.append(rail)
    spark = H.ring((sx * 0.360, -0.104 + sgn * 0.182, 1.604), 0.020, 0.014, name="lamp")
    H.assign(spark, thruster); parts.append(spark)
hub = H.dome((sx * 0.390, -0.104, 1.150), (0.062, 0.086, 0.086),
             rot=(0, math.radians(sx * 90), 0), thickness=0.016, name="shield_hub")
H.assign(hub, steel); parts.append(hub)
core = H.ellipsoid((sx * 0.404, -0.104, 1.150), (0.022, 0.044, 0.044), name="shield_core")
H.assign(core, cyan); parts.append(core)

# ------------------------------------------------- demolition mallet, left
# Held in the left hand, head down and slightly forward: reads instantly.
shaft_mat = H.mat_steel("Rook_Shaft", col=(0.17, 0.13, 0.085), rough=0.66)
hand_at = Vector((0.310, -0.048, 1.020))
head_at = Vector((0.372, -0.300, 0.372))
shaft_dir = head_at - hand_at
shaft_len = shaft_dir.length
shaft_mid = (hand_at + head_at) * 0.5
rot_shaft = shaft_dir.to_track_quat('Z', 'Y').to_euler()
shaft = H.ring(tuple(shaft_mid), 0.026, shaft_len + 0.150,
               rot=(rot_shaft.x, rot_shaft.y, rot_shaft.z), verts=18, name="mallet_shaft")
H.assign(shaft, shaft_mat); parts.append(shaft)
# grip collar in the hand
grip = H.ring(tuple(hand_at), 0.034, 0.130,
              rot=(rot_shaft.x, rot_shaft.y, rot_shaft.z), verts=18, name="mallet_grip")
H.assign(grip, rubber); parts.append(grip)

# head axis perpendicular to the shaft, roughly along world Y
head_rot = (rot_shaft.x, rot_shaft.y, rot_shaft.z + math.radians(90))
hhead = H.ring(tuple(head_at), 0.104, 0.400,
               rot=(head_rot[0], math.radians(90), head_rot[2]), verts=24, name="mallet_head")
H.assign(hhead, steel); parts.append(hhead)
for sgn in (-1, 1):
    face = H.ring(tuple(head_at + Vector((0, sgn * 0.196, 0))), 0.112, 0.036,
                  rot=(head_rot[0], math.radians(90), head_rot[2]), verts=24, name="mallet_face")
    H.assign(face, paint); parts.append(face)
band = H.ring(tuple(head_at), 0.110, 0.070,
              rot=(head_rot[0], math.radians(90), head_rot[2]), verts=24, name="mallet_band")
H.assign(band, paint_dark); parts.append(band)

# --- boots
for s in (-1, 1):
    sole = H.plate((s * 0.117, -0.062, 0.016), (0.156, 0.366, 0.032), bevel=0.012, name="sole")
    H.assign(sole, rubber); parts.append(sole)
    foot = H.plate((s * 0.117, -0.070, 0.078), (0.146, 0.324, 0.100), bevel=0.026,
                   segments=3, name="boot_foot")
    H.assign(foot, rubber); parts.append(foot)
    ankle = H.plate((s * 0.117, -0.016, 0.152), (0.130, 0.196, 0.146), bevel=0.028,
                    segments=3, name="boot_ankle")
    H.assign(ankle, rubber); parts.append(ankle)
    toe = H.dome((s * 0.117, -0.200, 0.080), (0.072, 0.084, 0.062), cut=-0.10,
                 thickness=0.016, name="toe_cap")
    H.assign(toe, steel); parts.append(toe)
    heel = H.plate((s * 0.117, 0.082, 0.044), (0.136, 0.094, 0.062), bevel=0.016, name="heel")
    H.assign(heel, rubber); parts.append(heel)
    bcu = H.ring((s * 0.117, -0.010, 0.216), 0.102, 0.046, name="boot_cuff")
    H.assign(bcu, paint_dark); parts.append(bcu)
    parts.extend(H.rivet_line((s * 0.168, -0.152, 0.086), (s * 0.168, 0.022, 0.086), 3, 0.011))

armour = H.join_objects(parts)
armour.name = "Rook_Armour"
print("[rook] armour", len(armour.data.vertices))

# ------------------------------------------------------- merge to one mesh
scene_meshes = [o for o in bpy.data.objects if o.type == 'MESH']
mats = []
bm = bmesh.new()
for o in scene_meshes:
    me = o.data.copy()
    me.transform(o.matrix_world)
    name_to_idx = {m.name: i for i, m in enumerate(mats)}
    remap = {}
    for i, m in enumerate(me.materials):
        if m is None:
            remap[i] = 0
            continue
        if m.name not in name_to_idx:
            mats.append(m)
            name_to_idx[m.name] = len(mats) - 1
        remap[i] = name_to_idx[m.name]
    for poly in me.polygons:
        poly.material_index = remap.get(poly.material_index, 0)
    bm.from_mesh(me)
    bpy.data.meshes.remove(me)

final = bpy.data.meshes.new("RookMesh")
bm.to_mesh(final)
bm.free()
for m in mats:
    final.materials.append(m)
tris0 = sum(len(p.vertices) - 2 for p in final.polygons)
print("[rook] merged tris", tris0, "mats", len(mats))

for o in list(bpy.data.objects):
    bpy.data.objects.remove(o, do_unlink=True)
rook = bpy.data.objects.new("Rook", final)
scene.collection.objects.link(rook)
bpy.context.view_layer.objects.active = rook
rook.select_set(True)

bm = bmesh.new()
bm.from_mesh(final)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0002)
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
bm.to_mesh(final)
bm.free()

# planar dissolve first keeps the boolean rims crisp under decimation
dec = rook.modifiers.new("Decimate", 'DECIMATE')
dec.decimate_type = 'COLLAPSE'
dec.ratio = min(1.0, float(TARGET_TRIS) / max(1, tris0))
dec.use_collapse_triangulate = True
es = rook.modifiers.new("EdgeSplit", 'EDGE_SPLIT')
es.split_angle = math.radians(32)

dg = bpy.context.evaluated_depsgraph_get()
baked = bpy.data.meshes.new_from_object(rook.evaluated_get(dg), depsgraph=dg)
print("[rook] game tris", sum(len(p.vertices) - 2 for p in baked.polygons), "mats", len(baked.materials))
rook.modifiers.clear()
rook.data = baked
baked.name = "RookMesh"
for p in baked.polygons:
    p.use_smooth = True
bpy.data.meshes.remove(final)

os.makedirs(OUT, exist_ok=True)
for o in bpy.data.objects:
    o.select_set(False)
rook.select_set(True)
bpy.context.view_layer.objects.active = rook
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "Rook.fbx"),
                         use_selection=False, apply_unit_scale=True, global_scale=1.0,
                         object_types={'MESH'}, mesh_smooth_type='FACE',
                         add_leaf_bones=False, bake_anim=False)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "Rook.blend"))
print("[rook] saved dims", tuple(round(v, 3) for v in rook.dimensions))

# ------------------------------------------------------------------ staging
H.ground_and_backdrop(scene, height=2.0)
H.studio(scene, centre=(0.0, 0.0, 1.12), key=360)
H.camera(scene, target=(0.0, 0.0, 1.06), dist=5.0, azimuth=-32, elev=4, lens=72)
H.render(os.path.join(TMP, "rook_v7_hero.png"), res=(820, 1120), samples=44, exposure=-0.2)
H.camera(scene, target=(0.0, 0.0, 1.84), dist=1.30, azimuth=-16, elev=2, lens=85)
H.render(os.path.join(TMP, "rook_v7_face.png"), res=(640, 760), samples=40, exposure=-0.1)
H.camera(scene, target=(0.0, 0.0, 1.06), dist=5.2, azimuth=0, elev=0, lens=70)
cam = bpy.context.scene.camera
cam.data.type = 'ORTHO'
cam.data.ortho_scale = 2.30
H.render(os.path.join(TMP, "rook_v7_front.png"), res=(620, 880), samples=28, exposure=-0.2)
print("DONE")
