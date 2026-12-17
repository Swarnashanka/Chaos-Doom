"""ROOK v2 anatomy pass - strict 8-head proportions, body only.

Renders orthographic front/side for proportion checking.
"""

import bpy
import bmesh
import math
import os
import sys
from mathutils import Vector, Euler

SCRIPT_DIR = r"C:\My Projects\Chaos Doom\game\ArtSource\scripts"
sys.path.insert(0, SCRIPT_DIR)
import hero_lib as H

H.reset_scene()
scene = bpy.context.scene

# 2.05 m tall, head 0.255 m => 8 heads
vols = []

# ---------------------------------------------------------------- head/neck
vols += [
    H.ellipsoid((0.0, 0.006, 1.925), (0.087, 0.105, 0.1275), name="cranium"),
    H.ellipsoid((0.0, -0.050, 1.845), (0.072, 0.075, 0.058), name="jaw"),
    H.ellipsoid((0.0, -0.085, 1.812), (0.042, 0.034, 0.030), name="chin"),
    H.ellipsoid((0.0, -0.098, 1.895), (0.021, 0.030, 0.038), name="nose"),
    H.ellipsoid((0.0, -0.075, 1.947), (0.066, 0.022, 0.019), name="brow"),
    H.ellipsoid((0.0, 0.020, 1.955), (0.078, 0.078, 0.080), name="skull_back"),
]
for s in (-1, 1):
    vols.append(H.ellipsoid((s * 0.058, -0.062, 1.900), (0.032, 0.030, 0.028), name="cheek"))
    vols.append(H.ellipsoid((s * 0.088, -0.004, 1.912), (0.013, 0.024, 0.036), name="ear"))
    vols.append(H.ellipsoid((s * 0.034, -0.086, 1.930), (0.026, 0.018, 0.016), name="orbit"))
vols.append(H.capsule((0.0, 0.014, 1.700), (0.0, 0.008, 1.832), 0.080, 0.070, name="neck"))

# ------------------------------------------------------------------- torso
vols += [
    H.ellipsoid((0.0, 0.030, 1.665), (0.130, 0.085, 0.060), name="traps"),
    H.ellipsoid((0.0, 0.000, 1.560), (0.200, 0.115, 0.080), name="clavicle"),
    H.ellipsoid((0.0, 0.002, 1.455), (0.195, 0.120, 0.125), name="ribcage"),
    H.ellipsoid((0.0, -0.070, 1.310), (0.082, 0.050, 0.115), name="abs"),
    H.ellipsoid((0.0, 0.000, 1.230), (0.158, 0.105, 0.080), name="waist"),
    H.ellipsoid((0.0, 0.004, 1.100), (0.170, 0.110, 0.110), name="pelvis"),
]
for s in (-1, 1):
    vols += [
        H.ellipsoid((s * 0.082, -0.088, 1.500), (0.092, 0.055, 0.065), name="pec"),
        H.ellipsoid((s * 0.155, 0.012, 1.395), (0.060, 0.085, 0.115), name="lat"),
        H.ellipsoid((s * 0.120, -0.022, 1.270), (0.050, 0.065, 0.095), name="oblique"),
        H.ellipsoid((s * 0.072, 0.062, 1.062), (0.085, 0.080, 0.090), name="glute"),
    ]

# -------------------------------------------------------------------- arms
for s in (-1, 1):
    vols += [
        H.ellipsoid((s * 0.235, 0.000, 1.590), (0.092, 0.095, 0.105), name="deltoid"),
        H.capsule((s * 0.245, 0.000, 1.575), (s * 0.275, -0.005, 1.335), 0.078, 0.062, name="upperarm"),
        H.ellipsoid((s * 0.268, -0.030, 1.440), (0.062, 0.062, 0.090), name="biceps"),
        H.ellipsoid((s * 0.277, -0.004, 1.318), (0.058, 0.058, 0.058), name="elbow"),
        H.capsule((s * 0.277, -0.006, 1.308), (s * 0.297, -0.022, 1.085), 0.070, 0.048, name="forearm"),
        H.ellipsoid((s * 0.300, -0.028, 1.010), (0.050, 0.035, 0.070), name="hand"),
        H.capsule((s * 0.300, -0.026, 0.985), (s * 0.300, -0.028, 0.918), 0.036, 0.030, name="fingers"),
        H.ellipsoid((s * 0.262, -0.060, 1.000), (0.024, 0.026, 0.038), name="thumb"),
    ]

# -------------------------------------------------------------------- legs
for s in (-1, 1):
    vols += [
        H.capsule((s * 0.105, 0.000, 1.070), (s * 0.112, -0.005, 0.610), 0.112, 0.082, name="thigh"),
        H.ellipsoid((s * 0.108, -0.040, 0.860), (0.092, 0.075, 0.150), name="quad"),
        H.ellipsoid((s * 0.112, -0.008, 0.590), (0.075, 0.080, 0.075), name="knee"),
        H.capsule((s * 0.112, 0.000, 0.580), (s * 0.115, 0.004, 0.130), 0.072, 0.045, name="shin"),
        H.ellipsoid((s * 0.115, 0.030, 0.420), (0.062, 0.070, 0.130), name="calf"),
        H.ellipsoid((s * 0.115, -0.050, 0.052), (0.058, 0.130, 0.048), name="foot"),
        H.ellipsoid((s * 0.115, -0.135, 0.040), (0.050, 0.058, 0.034), name="toe"),
    ]

body = H.fuse(vols, "Rook_Body", voxel=0.008, smooth_iters=5, smooth_factor=0.5, subdiv=0)
print("[v2] verts", len(body.data.vertices), "dims", tuple(round(v, 3) for v in body.dimensions))

# hair / beard caps
hairmat = H.mat_hair("Rook_Hair")
skin = H.mat_skin("Rook_Skin")
H.assign(body, skin)

hair_cap = H.dome((0.0, 0.012, 1.940), (0.094, 0.110, 0.098), cut=-0.05, thickness=0.010, name="hair_cap")
H.assign(hair_cap, hairmat)
beard = H.dome((0.0, -0.040, 1.862), (0.086, 0.094, 0.108), cut=-0.15, thickness=0.022, name="beard")
H.assign(beard, hairmat)

# ------------------------------------------------------------- clay renders
H.ground_and_backdrop(scene, height=2.0)
H.studio(scene, centre=(0.0, 0.0, 1.10), key=520)
cam = H.camera(scene, target=(0.0, 0.0, 1.03), dist=5.5, azimuth=0, elev=0, lens=70)
cam.data.type = 'ORTHO'
cam.data.ortho_scale = 2.25
H.render(r"C:\Users\swarn\AppData\Local\Temp\opencode\rook_v2_front.png", res=(700, 1000), samples=24, exposure=-0.2)

cam = H.camera(scene, target=(0.0, 0.0, 1.03), dist=5.5, azimuth=90, elev=0, lens=70)
cam.data.type = 'ORTHO'
cam.data.ortho_scale = 2.25
H.render(r"C:\Users\swarn\AppData\Local\Temp\opencode\rook_v2_side.png", res=(700, 1000), samples=24, exposure=-0.2)
print("DONE")
