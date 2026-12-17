"""ROOK v3 - metaball anatomy, shell hair, proportion check."""

import bpy
import bmesh
import math
import sys
from mathutils import Vector, Euler

sys.path.insert(0, r"C:\My Projects\Chaos Doom\game\ArtSource\scripts")
import importlib
import hero_lib
importlib.reload(hero_lib)
import hero_lib as H

H.reset_scene()
scene = bpy.context.scene

# ------------------------------------------------------------------ anatomy
# (location, half-extents in metres). Blended by metaball field.
E = []

# head base
E += [
    ((0.0, 0.004, 1.928), (0.084, 0.100, 0.122)),
    ((0.0, -0.052, 1.856), (0.070, 0.072, 0.062)),
    ((0.0, -0.080, 1.826), (0.040, 0.040, 0.038)),
    ((0.0, -0.090, 1.900), (0.020, 0.030, 0.040)),
    ((0.0, -0.072, 1.944), (0.062, 0.026, 0.020)),
    ((0.0, 0.012, 1.700), (0.072, 0.072, 0.070)),   # neck low
    ((0.0, 0.006, 1.790), (0.066, 0.066, 0.062)),   # neck high
]
for s in (-1, 1):
    E += [
        ((s * 0.056, -0.060, 1.902), (0.030, 0.030, 0.028)),  # cheek
        ((s * 0.086, -0.002, 1.912), (0.014, 0.024, 0.036)),  # ear
    ]

# torso
E += [
    ((0.0, 0.026, 1.664), (0.122, 0.080, 0.058)),   # traps
    ((0.0, 0.000, 1.556), (0.186, 0.112, 0.078)),   # clavicle shelf
    ((0.0, 0.002, 1.452), (0.180, 0.116, 0.120)),   # ribcage
    ((0.0, -0.066, 1.312), (0.080, 0.048, 0.112)),  # abdominals
    ((0.0, 0.000, 1.234), (0.150, 0.100, 0.078)),   # waist
    ((0.0, 0.004, 1.104), (0.162, 0.106, 0.104)),   # pelvis
]
for s in (-1, 1):
    E += [
        ((s * 0.080, -0.084, 1.498), (0.086, 0.052, 0.062)),   # pec
        ((s * 0.148, 0.012, 1.392), (0.058, 0.082, 0.110)),    # lat
        ((s * 0.116, -0.020, 1.272), (0.048, 0.062, 0.092)),   # oblique
        ((s * 0.070, 0.060, 1.064), (0.082, 0.078, 0.088)),    # glute
    ]

# arms
for s in (-1, 1):
    E += [
        ((s * 0.228, 0.000, 1.588), (0.086, 0.090, 0.098)),            # deltoid
        ((s * 0.250, -0.002, 1.470), (0.068, 0.070, 0.090)),           # upper arm
        ((s * 0.266, -0.020, 1.420), (0.058, 0.060, 0.070)),           # biceps
        ((s * 0.276, -0.004, 1.322), (0.056, 0.056, 0.056)),           # elbow
        ((s * 0.286, -0.012, 1.210), (0.058, 0.060, 0.070)),           # forearm
        ((s * 0.296, -0.022, 1.100), (0.046, 0.048, 0.056)),           # wrist
    ]

# legs
for s in (-1, 1):
    E += [
        ((s * 0.104, 0.000, 0.960), (0.104, 0.108, 0.126)),            # upper thigh
        ((s * 0.108, -0.008, 0.800), (0.096, 0.100, 0.140)),           # mid thigh
        ((s * 0.110, -0.004, 0.640), (0.078, 0.084, 0.096)),           # above knee
        ((s * 0.112, -0.006, 0.578), (0.070, 0.074, 0.070)),           # knee
        ((s * 0.114, 0.006, 0.470), (0.066, 0.072, 0.090)),            # upper calf
        ((s * 0.115, 0.020, 0.372), (0.058, 0.066, 0.096)),            # calf
        ((s * 0.115, 0.004, 0.230), (0.044, 0.048, 0.086)),            # shin
        ((s * 0.115, 0.004, 0.120), (0.040, 0.044, 0.052)),            # ankle
    ]

body = H.metabody("Rook_Body", E, resolution=0.009, threshold=0.6)
H.fuse([body], "Rook_Body", voxel=0.008, smooth_iters=6, smooth_factor=0.6, subdiv=1)
body = bpy.data.objects["Rook_Body"]
print("[v3] body", len(body.data.vertices), tuple(round(v, 3) for v in body.dimensions))

# ------------------------------------------------------------------ hands
hand_parts = []
for s in (-1, 1):
    hand_parts.append(H.ellipsoid((s * 0.298, -0.026, 1.036), (0.046, 0.034, 0.048), name="palm"))
    for i, (dx, dy) in enumerate(((-0.026, -0.014), (-0.008, -0.022), (0.010, -0.020), (0.026, -0.012))):
        hand_parts.append(H.capsule(
            (s * (0.298 + dx * s * 0 + dx), -0.026 + dy, 1.006),
            (s * (0.298 + dx), -0.030 + dy * 1.3, 0.944), 0.013, 0.010, seg=12, name="finger"))
    hand_parts.append(H.capsule((s * 0.264, -0.056, 1.020), (s * 0.276, -0.084, 0.986), 0.015, 0.012, seg=12, name="thumb"))
hands = H.fuse(hand_parts, "Rook_Hands", voxel=0.005, smooth_iters=3, smooth_factor=0.4, subdiv=1)
print("[v3] hands", len(hands.data.vertices))

# ------------------------------------------------------------------ feet
foot_parts = []
for s in (-1, 1):
    foot_parts.append(H.ellipsoid((s * 0.115, -0.052, 0.062), (0.052, 0.100, 0.052), name="foot"))
    foot_parts.append(H.ellipsoid((s * 0.115, -0.130, 0.040), (0.046, 0.058, 0.032), name="toe"))
    foot_parts.append(H.ellipsoid((s * 0.115, 0.010, 0.062), (0.044, 0.048, 0.058), name="heel"))
feet = H.fuse(foot_parts, "Rook_Feet", voxel=0.006, smooth_iters=3, smooth_factor=0.4, subdiv=1)

# ------------------------------------------------------------------ skin/suit
skin = H.mat_skin("Rook_Skin")
suit = H.mat_rubber("Rook_Suit", col=(0.052, 0.054, 0.060))
H.assign(body, suit)
skinm = body.data.materials.new(skin.name) if False else None
body.data.materials.append(skin)
for f in body.data.polygons:
    c = f.center
    if (c.z > 1.782 and abs(c.x) < 0.12) or (1.735 < c.z <= 1.782 and abs(c.x) < 0.09):
        f.material_index = 1
H.assign(hands, skin)
H.assign(feet, suit)

# ------------------------------------------------------------------ hair
hairmat = H.mat_hair("Rook_Hair")

def scalp(co):
    # crown and back of the skull, hairline above the brow
    if co.z > 1.985:
        return True
    if co.z > 1.930 and co.y > -0.052:
        return True
    if co.y > 0.020 and co.z > 1.880:
        return True
    return False

hair = H.shell(body, scalp, thickness=0.016, name="Rook_Hair", grow=1.008)
H.assign(hair, hairmat)

def beard_zone(co):
    if not (1.795 < co.z < 1.905):
        return False
    if co.y < -0.062:          # front of face
        # leave the mouth area open
        return co.z < 1.858 or co.z > 1.888
    return co.y > -0.020      # jawline sides and under-chin

beard = H.shell(body, beard_zone, thickness=0.020, name="Rook_Beard", grow=1.004)
H.assign(beard, hairmat)

# brows + eyes
eye_mat = bpy.data.materials.new("Rook_Eye")
eb = H._bsdf(eye_mat)
eb.inputs["Base Color"].default_value = (0.09, 0.075, 0.065, 1.0)
eb.inputs["Roughness"].default_value = 0.10
for s in (-1, 1):
    eye = H.ellipsoid((s * 0.034, -0.086, 1.918), (0.012, 0.010, 0.011), name="eye")
    H.assign(eye, eye_mat)
    brow = H.ellipsoid((s * 0.036, -0.086, 1.941), (0.028, 0.012, 0.009),
                       rot=(0, s * math.radians(8), 0), name="brow")
    H.assign(brow, hairmat)

# ---------------------------------------------------------------- renders
H.ground_and_backdrop(scene, height=2.0)
H.studio(scene, centre=(0.0, 0.0, 1.10), key=520)
cam = H.camera(scene, target=(0.0, 0.0, 1.03), dist=5.5, azimuth=0, elev=0, lens=70)
cam.data.type = 'ORTHO'
cam.data.ortho_scale = 2.25
H.render(r"C:\Users\swarn\AppData\Local\Temp\opencode\rook_v3_front.png", res=(700, 1000), samples=24, exposure=-0.2)

cam = H.camera(scene, target=(0.0, 0.0, 1.03), dist=5.5, azimuth=90, elev=0, lens=70)
cam.data.type = 'ORTHO'
cam.data.ortho_scale = 2.25
H.render(r"C:\Users\swarn\AppData\Local\Temp\opencode\rook_v3_side.png", res=(700, 1000), samples=24, exposure=-0.2)
print("DONE")
