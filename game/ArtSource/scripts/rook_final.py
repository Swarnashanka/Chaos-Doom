"""ROOK final - metaball anatomy + form-fitting armour + hero renders."""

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

OUT_BLEND = r"C:\My Projects\Chaos Doom\game\Assets\_Project\Art\Characters\Rook\Rook.blend"
TMP = r"C:\Users\swarn\AppData\Local\Temp\opencode"

H.reset_scene()
scene = bpy.context.scene

# ------------------------------------------------------------------ anatomy
E = []
# head: cranium, brow, nose bridge/tip, cheeks, jaw corners, chin, lips
E += [
    ((0.0, 0.006, 1.905), (0.082, 0.098, 0.118)),
    ((0.0, 0.030, 1.930), (0.074, 0.076, 0.080)),
    ((0.0, -0.070, 1.930), (0.058, 0.028, 0.022)),   # brow ridge
    ((0.0, -0.092, 1.898), (0.018, 0.030, 0.036)),   # nose
    ((0.0, -0.075, 1.856), (0.044, 0.040, 0.034)),   # maxilla/mouth
    ((0.0, -0.062, 1.820), (0.048, 0.046, 0.038)),   # chin/jaw front
    ((0.0, 0.012, 1.726), (0.074, 0.076, 0.075)),    # neck low
    ((0.0, 0.004, 1.800), (0.068, 0.070, 0.062)),    # neck high
]
for s in (-1, 1):
    E += [
        ((s * 0.054, -0.056, 1.898), (0.030, 0.032, 0.030)),  # cheekbone
        ((s * 0.062, -0.030, 1.838), (0.032, 0.038, 0.036)),  # jaw corner
        ((s * 0.084, 0.000, 1.908), (0.013, 0.023, 0.034)),   # ear
    ]

# torso
E += [
    ((0.0, 0.024, 1.680), (0.130, 0.082, 0.062)),   # traps raised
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

# arms
for s in (-1, 1):
    E += [
        ((s * 0.230, 0.000, 1.594), (0.088, 0.092, 0.100)),
        ((s * 0.252, -0.002, 1.474), (0.070, 0.072, 0.092)),
        ((s * 0.268, -0.020, 1.424), (0.060, 0.062, 0.072)),
        ((s * 0.278, -0.004, 1.326), (0.056, 0.056, 0.056)),
        ((s * 0.288, -0.012, 1.214), (0.058, 0.060, 0.072)),
        ((s * 0.298, -0.022, 1.104), (0.046, 0.048, 0.058)),
    ]

# legs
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
skin = H.mat_skin("Rook_Skin", tint=(0.45, 0.31, 0.245))
suit = H.mat_rubber("Rook_Suit", col=(0.045, 0.047, 0.052))
hairm = H.mat_hair("Rook_Hair", col=(0.048, 0.038, 0.031))
steel = H.mat_steel("Rook_Steel", col=(0.235, 0.245, 0.265), rough=0.38)
paint = H.mat_paint("Rook_Orange", base=(0.60, 0.225, 0.045), rough=0.45, wear=0.55)
paint_dark = H.mat_paint("Rook_OrangeDark", base=(0.30, 0.110, 0.030), rough=0.55, wear=0.6)
rubber = H.mat_rubber("Rook_Rubber", col=(0.026, 0.026, 0.029))
cyan = H.mat_emit("Rook_Cyan", (0.08, 0.82, 1.0), 11.0)
amber = H.mat_emit("Rook_Amber", (1.0, 0.52, 0.10), 2.5)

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

# ------------------------------------------------------------- hair & beard
hair_cap = H.dome((0.0, 0.014, 1.948), (0.092, 0.106, 0.092), cut=-0.02,
                  thickness=0.012, name="Rook_Hair")
H.assign(hair_cap, hairm)
beard = H.dome((0.0, -0.036, 1.858), (0.080, 0.086, 0.076), cut=0.12,
               thickness=0.030, name="Rook_Beard")
H.assign(beard, hairm)
moustache = H.ellipsoid((0.0, -0.086, 1.868), (0.040, 0.026, 0.014), name="Rook_Moustache")
H.assign(moustache, hairm)

eye_mat = bpy.data.materials.new("Rook_Eye")
eb = H._bsdf(eye_mat)
eb.inputs["Base Color"].default_value = (0.085, 0.070, 0.060, 1.0)
eb.inputs["Roughness"].default_value = 0.08
for s in (-1, 1):
    eye = H.ellipsoid((s * 0.035, -0.086, 1.918), (0.012, 0.011, 0.011), name="eye")
    H.assign(eye, eye_mat)
    brow = H.ellipsoid((s * 0.037, -0.088, 1.944), (0.030, 0.013, 0.010),
                       rot=(0, s * math.radians(9), 0), name="brow")
    H.assign(brow, hairm)

# ------------------------------------------------------------------- armour
def pauldron_region(s):
    c = Vector((s * 0.232, 0.000, 1.596))
    def pred(co):
        return (co - c).length < 0.128 and co.z > 1.500
    return pred


def cut(name, pred, grow=1.035, thickness=0.024, mat=None, bevel=0.005, smooth=3):
    sh = H.shell(body, pred, thickness=thickness, name=name, grow=grow)
    if smooth:
        sm = sh.modifiers.new("Smooth", 'SMOOTH')
        sm.iterations = smooth
        sm.factor = 0.5
        H.apply_mod(sh, "Smooth")
    if bevel:
        bv = sh.modifiers.new("Bevel", 'BEVEL')
        bv.width = bevel
        bv.segments = 2
        bv.limit_method = 'ANGLE'
        bv.angle_limit = math.radians(50)
        H.apply_mod(sh, "Bevel")
    H.shade_smooth(sh)
    if mat is not None:
        H.assign(sh, mat)
    return sh

parts = []

# cuirass over chest & back
def torso_region(co):
    return 1.276 < co.z < 1.588 and abs(co.x) < 0.232 and not (abs(co.x) > 0.175 and co.z < 1.55)

cuirass = cut("cuirass", torso_region, grow=1.045, thickness=0.028, mat=paint)
parts.append(cuirass)

# collar
def collar_region(co):
    return 1.640 < co.z < 1.706 and (co.x ** 2 + co.y ** 2) < 0.016

collar = cut("collar", collar_region, grow=1.06, thickness=0.018, mat=steel)
parts.append(collar)

# pauldrons
for s in (-1, 1):
    parts.append(cut("pauldron", pauldron_region(s), grow=1.06, thickness=0.030, mat=paint))

# upper arm cuffs
def cuff_region(co):
    return 1.352 < co.z < 1.452 and abs(co.x) > 0.175

parts.append(cut("cuffs", cuff_region, grow=1.05, thickness=0.020, mat=paint_dark))

# gauntlets
def gaunt_region(co):
    return 1.030 < co.z < 1.268 and abs(co.x) > 0.212

parts.append(cut("gauntlets", gaunt_region, grow=1.035, thickness=0.022, mat=steel))

# belt
def belt_region(co):
    return 1.154 < co.z < 1.212

parts.append(cut("belt", belt_region, grow=1.055, thickness=0.026, mat=paint_dark))

# tassets (skirt plates, front and sides)
def tasset_region(co):
    return 1.012 < co.z < 1.156 and co.y < 0.030 and abs(co.x) < 0.20

parts.append(cut("tassets", tasset_region, grow=1.06, thickness=0.024, mat=paint))

# thigh plates
def thigh_region(co):
    return 0.700 < co.z < 1.020 and co.y < 0.020 and abs(co.x) > 0.010

parts.append(cut("thigh_plates", thigh_region, grow=1.05, thickness=0.024, mat=paint))

# knee guards
def knee_region(co):
    return 0.528 < co.z < 0.640 and co.y < 0.030

parts.append(cut("knee_guards", knee_region, grow=1.055, thickness=0.026, mat=steel))

# greaves
def greave_region(co):
    return 0.145 < co.z < 0.512 and co.y < 0.035

parts.append(cut("greaves", greave_region, grow=1.05, thickness=0.024, mat=paint))

# boots
for s in (-1, 1):
    sole = H.plate((s * 0.115, -0.062, 0.018), (0.150, 0.360, 0.036), bevel=0.014, name="sole")
    H.assign(sole, rubber)
    parts.append(sole)
    upper = H.plate((s * 0.115, -0.058, 0.086), (0.140, 0.330, 0.110), bevel=0.028,
                    segments=3, name="boot_upper")
    H.assign(upper, rubber)
    parts.append(upper)
    toe = H.dome((s * 0.115, -0.168, 0.086), (0.072, 0.092, 0.062), cut=-0.1,
                 thickness=0.018, name="toe_cap")
    H.assign(toe, steel)
    parts.append(toe)
    cuffb = H.ring((s * 0.115, -0.030, 0.150), 0.096, 0.050, name="boot_cuff")
    H.assign(cuffb, paint_dark)
    parts.append(cuffb)

# sternum ridge + rivets
ridge = H.plate((0.0, -0.155, 1.420), (0.055, 0.030, 0.270), bevel=0.010, name="ridge")
H.assign(ridge, steel)
parts.append(ridge)
for s in (-1, 1):
    parts.extend(H.rivet_line((s * 0.088, -0.162, 1.556), (s * 0.088, -0.162, 1.300), 5, 0.013))

# shoulder straps
for s in (-1, 1):
    strap = H.plate((s * 0.118, -0.010, 1.612), (0.080, 0.170, 0.024),
                    rot=(0, s * math.radians(-14), 0), bevel=0.008, name="strap")
    H.assign(strap, paint_dark)
    parts.append(strap)

# belt buckle
buckle = H.plate((0.0, -0.140, 1.184), (0.090, 0.030, 0.076), bevel=0.014, name="buckle")
H.assign(buckle, steel)
parts.append(buckle)

# ------------------------------------------------------------------ jetpack
frame = H.plate((0.0, 0.168, 1.420), (0.300, 0.055, 0.340), bevel=0.018, name="pack_frame")
H.assign(frame, steel)
parts.append(frame)
for s in (-1, 1):
    tank = H.ring((s * 0.092, 0.212, 1.410), 0.062, 0.420, name="tank")
    H.assign(tank, paint_dark)
    parts.append(tank)
    cap = H.dome((s * 0.092, 0.212, 1.618), (0.062, 0.062, 0.054), cut=0.0,
                 thickness=0.012, name="tank_cap")
    H.assign(cap, steel)
    parts.append(cap)
    noz = H.ring((s * 0.092, 0.212, 1.176), 0.044, 0.080, name="nozzle")
    H.assign(noz, steel)
    parts.append(noz)
    glow = H.ring((s * 0.092, 0.212, 1.132), 0.032, 0.014, name="thruster")
    H.assign(glow, cyan)
    parts.append(glow)
    line = H.ring((s * 0.132, 0.160, 1.470), 0.011, 0.300,
                  rot=(math.radians(14), 0, 0), verts=10, name="fuel_line")
    H.assign(line, cyan)
    parts.append(line)

# ------------------------------------------------------------------- shield
sx = -1
shield_frame = H.plate((sx * 0.352, -0.070, 1.120), (0.050, 0.620, 1.040),
                       rot=(0, sx * math.radians(6), math.radians(-8)), bevel=0.030,
                       segments=3, name="shield_frame")
H.assign(shield_frame, steel)
parts.append(shield_frame)
shield_face = H.plate((sx * 0.382, -0.070, 1.120), (0.020, 0.500, 0.860),
                      rot=(0, sx * math.radians(6), math.radians(-8)), bevel=0.018,
                      segments=2, name="shield_face")
H.assign(shield_face, cyan)
parts.append(shield_face)
for sgn in (-1, 1):
    edge = H.plate((sx * 0.372, -0.070 + sgn * 0.268, 1.120), (0.036, 0.062, 0.980),
                   rot=(0, sx * math.radians(6), math.radians(-8)), bevel=0.014, name="shield_edge")
    H.assign(edge, paint)
    parts.append(edge)
boss = H.dome((sx * 0.402, -0.070, 1.120), (0.075, 0.090, 0.090),
              rot=(0, sx * math.radians(90), 0), thickness=0.018, name="shield_boss")
H.assign(boss, steel)
parts.append(boss)

# --------------------------------------------------------------- sledgehammer
shaft_mat = H.mat_steel("Rook_Shaft", col=(0.19, 0.14, 0.09), rough=0.62)
shaft = H.ring((0.330, 0.060, 1.380), 0.024, 1.060,
               rot=(math.radians(-14), math.radians(12), 0), verts=16, name="hammer_shaft")
H.assign(shaft, shaft_mat)
parts.append(shaft)
hhead = H.plate((0.430, 0.180, 1.856), (0.120, 0.260, 0.160),
                rot=(0, math.radians(12), math.radians(12)), bevel=0.020, name="hammer_head")
H.assign(hhead, steel)
parts.append(hhead)
hband = H.plate((0.430, 0.180, 1.856), (0.128, 0.080, 0.168),
                rot=(0, math.radians(12), math.radians(12)), bevel=0.014, name="hammer_band")
H.assign(hband, paint)
parts.append(hband)

armour = H.join_objects(parts)
armour.name = "Rook_Armour"
print("[rook] armour", len(armour.data.vertices))

# ------------------------------------------------------------------ staging
H.ground_and_backdrop(scene, height=2.0)
H.studio(scene, centre=(0.0, 0.0, 1.12), key=340)
cam = H.camera(scene, target=(0.0, 0.0, 1.06), dist=5.2, azimuth=-30, elev=4, lens=70)
H.render(os.path.join(TMP, "rook_v4_hero.png"), res=(820, 1120), samples=40, exposure=-0.15)

cam = H.camera(scene, target=(0.0, 0.0, 1.06), dist=5.4, azimuth=0, elev=0, lens=70)
cam.data.type = 'ORTHO'
cam.data.ortho_scale = 2.25
H.render(os.path.join(TMP, "rook_v4_front.png"), res=(640, 900), samples=28, exposure=-0.2)

cam = H.camera(scene, target=(0.0, 0.0, 1.06), dist=5.4, azimuth=90, elev=0, lens=70)
cam.data.type = 'ORTHO'
cam.data.ortho_scale = 2.25
H.render(os.path.join(TMP, "rook_v4_side.png"), res=(640, 900), samples=28, exposure=-0.2)
print("DONE")
