"""ROOK stage 2: hair, beard, moustache and brows as tapered geometry shells.

Both earlier attempts failed for the same reason: a hard boundary.  Face-level
material painting gave a box (a beard is not a rectangle) and the shader version
read as a bandit mask, and neither survives an FBX export.

Here each region is a smooth scalar field evaluated per vertex on the real
MakeHuman head.  Vertices are pushed out along their own normals by
``mask * thickness``, so the shell fades back into the skull at its edge, and
faces below a small cutoff are dropped.  The rim is therefore sub-millimetre and
the silhouette stays smooth, while the result is ordinary mesh that Unity gets.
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
WORK = r"C:\My Projects\Chaos Doom\game\ArtSource\work"

bpy.ops.wm.open_mainfile(filepath=os.path.join(WORK, "rook_body.blend"))
scene = bpy.context.scene
body = bpy.data.objects["Rook_Body"]

# Head landmarks measured off the built body: eyes at z = 1.870, chin at 1.740,
# crown 1.991, face front y = -0.19, back of the skull y = +0.05.
EYE_Z = 1.870


def set_in(node, name, value):
    if name in node.inputs:
        node.inputs[name].default_value = value


def new_mat(name):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    for n in list(nt.nodes):
        if n.type != 'OUTPUT_MATERIAL':
            nt.nodes.remove(n)
    out = next(n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL')
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat, nt, bsdf


def hair_material(name, dark, light, rough=0.40, strand_scale=180.0):
    mat, nt, bsdf = new_mat(name)
    # hide the shell's inner surface: at the hairline the rim would otherwise
    # catch the key light and read as a bright band
    mat.use_backface_culling = True
    noise = nt.nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 12.0
    noise.inputs["Detail"].default_value = 8.0
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = 0.32
    ramp.color_ramp.elements[0].color = (*dark, 1.0)
    ramp.color_ramp.elements[1].position = 0.74
    ramp.color_ramp.elements[1].color = (*light, 1.0)
    nt.links.new(noise.outputs["Fac"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], bsdf.inputs["Base Color"])

    strands = nt.nodes.new("ShaderNodeTexWave")
    strands.wave_type = 'BANDS'
    strands.bands_direction = 'Z'
    strands.inputs["Scale"].default_value = strand_scale
    strands.inputs["Distortion"].default_value = 18.0
    strands.inputs["Detail"].default_value = 5.0
    bump = nt.nodes.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.5
    bump.inputs["Distance"].default_value = 0.0009
    nt.links.new(strands.outputs["Fac"], bump.inputs["Height"])
    nt.links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])

    set_in(bsdf, "Roughness", rough)
    set_in(bsdf, "Metallic", 0.0)
    set_in(bsdf, "Specular IOR Level", 0.28)
    set_in(bsdf, "Sheen Weight", 0.0)
    return mat


hair_mat = hair_material("Rook_Hair", (0.026, 0.018, 0.013), (0.070, 0.050, 0.036),
                         rough=0.74, strand_scale=200.0)
beard_mat = hair_material("Rook_BeardMat", (0.020, 0.014, 0.010), (0.062, 0.046, 0.034),
                          rough=0.80, strand_scale=240.0)
brow_mat = hair_material("Rook_Brow", (0.014, 0.010, 0.008), (0.044, 0.032, 0.024),
                         rough=0.82, strand_scale=300.0)


# --------------------------------------------------------------------- masks
def sstep(x, a, b):
    """Smoothstep that tolerates a > b (inverted ramps)."""
    if a == b:
        return 1.0 if x >= b else 0.0
    t = (x - a) / (b - a)
    t = 0.0 if t < 0.0 else (1.0 if t > 1.0 else t)
    return t * t * (3.0 - 2.0 * t)


def mask_hair(co):
    x, y, z = co
    ax = abs(x)
    # short crop with receding temples: the hairline climbs at the corners
    back = sstep(y, -0.030, 0.055)
    line = 1.950 - 0.104 * back + 0.016 * sstep(ax, 0.042, 0.074)
    m = sstep(z, line - 0.010, line + 0.003)
    # temple / sideburn strip in front of the ears
    side = (sstep(ax, 0.056, 0.070) * (1.0 - sstep(ax, 0.088, 0.100))
            * sstep(z, 1.876, 1.892) * (1.0 - sstep(y, 0.006, 0.026))
            * (1.0 - sstep(z, 1.962, 1.934)))
    return max(m, side)


def mask_beard(co):
    x, y, z = co
    ax = abs(x)
    # Beard line as a V: high at the sideburn, dipping at the mouth corner,
    # rising again across the upper lip. A straight height threshold cannot
    # describe this, which is why the earlier passes read as a chinstrap.
    if ax >= 0.045:
        line = 1.800 + (ax - 0.045) * (0.068 / 0.030)
    else:
        line = 1.800 + (0.045 - ax) * (0.018 / 0.045)
    m = 1.0 - sstep(z, line - 0.010, line + 0.004)
    # sideburn ribbon tying the beard to the hairline, kept in FRONT of the
    # ear: the ribbon used to run back to y +0.014, straight across the ear
    sideburn = (sstep(ax, 0.064, 0.074) * (1.0 - sstep(ax, 0.086, 0.096))
                * sstep(z, 1.790, 1.808) * (1.0 - sstep(z, 1.888, 1.900))
                * (1.0 - sstep(y, -0.080, -0.060)))
    m = max(m, sideburn)
    # The ear sticks out at y -0.055..-0.015, z 1.815..1.885.  A beard shell
    # that climbs the side of the head there is a 12 mm inflated copy of the
    # ear, and it rendered as a crushed lump bolted to the temple.  Above the
    # jaw line the beard is held to the cheek in front of the ear instead.
    front = 1.0 - sstep(y, -0.078, -0.060)
    ear_guard = 1.0 - (sstep(z, 1.796, 1.810) * (1.0 - front)
                       * sstep(ax, 0.048, 0.062))
    m *= ear_guard
    # front and sides only, never round the back of the neck
    m *= 1.0 - sstep(y, 0.030, 0.055)
    # stop above the neck
    m *= sstep(z, 1.726, 1.746)
    # keep the lips clear
    dx = x / 0.036
    dz = (z - 1.796) / 0.016
    lip = math.sqrt(dx * dx + dz * dz)
    m *= sstep(lip, 0.92, 1.18)
    return m


def mask_moustache(co):
    x, y, z = co
    ax = abs(x)
    m = sstep(z, 1.806, 1.813) * (1.0 - sstep(z, 1.822, 1.829))
    m *= 1.0 - sstep(ax, 0.034, 0.044)
    m *= 1.0 - sstep(y, -0.124, -0.104)
    return m


def mask_brow(co):
    x, y, z = co
    ax = abs(x)
    # sit on the brow ridge just over the eyes (eyes are at z 1.870); the
    # first version floated at z 1.90 as two detached dark bars.  The band
    # follows an arch (peak above the outer third of the eye, drooping at the
    # temple) and thins toward the tail so it stops reading as a black brick.
    zc = 1.8845 + 0.0032 * math.exp(-((ax - 0.035) / 0.013) ** 2)
    zc -= 0.0042 * sstep(ax, 0.040, 0.058)
    hh = 0.0042 * (1.0 - 0.50 * sstep(ax, 0.036, 0.058))
    m = sstep(z, zc - hh, zc - hh + 0.0022)
    m *= 1.0 - sstep(z, zc + hh - 0.0022, zc + hh)
    m *= sstep(ax, 0.012, 0.019) * (1.0 - sstep(ax, 0.043, 0.057))
    m *= 1.0 - sstep(y, -0.150, -0.120)
    return m


# --------------------------------------------------------------------- shell
def mask_shell(src, name, mask_fn, thickness, mat, cutoff=0.12, bump=0.0015):
    me = src.data.copy()
    ob = bpy.data.objects.new(name, me)
    scene.collection.objects.link(ob)
    me.materials.clear()
    me.materials.append(mat)

    bm = bmesh.new()
    bm.from_mesh(me)
    bm.normal_update()
    mask = {}
    for v in bm.verts:
        val = mask_fn(v.co)
        mask[v.index] = val
        v.co += v.normal * (val * thickness)
    drop = [f for f in bm.faces
            if sum(mask[v.index] for v in f.verts) / len(f.verts) < cutoff]
    bmesh.ops.delete(bm, geom=drop, context='FACES')
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces],
                     context='VERTS')
    # feather the rim: relax the boundary loop onto the skull for a clean edge
    for _ in range(3):
        boundary = [v for v in bm.verts if v.is_boundary]
        if not boundary:
            break
        targets = []
        for v in boundary:
            nbrs = [e.other_vert(v) for e in v.link_edges]
            avg = Vector()
            for n in nbrs:
                avg += n.co
            targets.append(v.co.lerp(avg / len(nbrs), 0.5))
        for v, co in zip(boundary, targets):
            v.co = co
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.normal_update()
    # a whisper of thickness variation so it is not a plastic cap
    for v in bm.verts:
        n = math.sin(v.co.x * 210.0) * math.cos(v.co.z * 190.0)
        v.co += v.normal * (n * bump)
    bm.to_mesh(me)
    bm.free()
    for f in me.polygons:
        f.use_smooth = True
    print("[face] %-12s %6d verts %6d faces" % (name, len(me.vertices), len(me.polygons)))
    return ob


hair = mask_shell(body, "Rook_Hair", mask_hair, 0.0125, hair_mat, 0.16)
beard = mask_shell(body, "Rook_Beard", mask_beard, 0.0120, beard_mat, 0.14)
moust = mask_shell(body, "Rook_Moustache", mask_moustache, 0.0090, beard_mat, 0.18)
brows = [mask_shell(body, "Rook_Brow_%s" % ("L" if s > 0 else "R"),
                    (lambda co, s=s: mask_brow(co) if co.x * s > 0.0 else 0.0),
                    0.0024, brow_mat, 0.10, bump=0.0004)
         for s in (-1, 1)]

# ------------------------------------------------------------------- render
H.ground_and_backdrop(scene, height=2.0)
H.studio(scene, centre=(0.0, 0.0, 1.60), key=110)
H.camera(scene, target=(0.0, 0.0, 1.865), dist=0.95, azimuth=-14, elev=2, lens=85)
H.render(os.path.join(TMP, "mk_face7.png"), res=(660, 780), samples=56, exposure=-0.3)
H.camera(scene, target=(0.0, 0.0, 1.865), dist=0.95, azimuth=34, elev=0, lens=85)
H.render(os.path.join(TMP, "mk_face7_side.png"), res=(560, 700), samples=48, exposure=-0.3)

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(WORK, "rook_face.blend"))
print("DONE")
