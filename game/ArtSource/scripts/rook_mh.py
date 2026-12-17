"""ROOK from MakeHuman (MPFB) - stage 1: body, targets, eyes, skin.

Produces a realistic 1.99 m tank body with a weathered bearded face pipeline.
Saves ArtSource/work/rook_body.blend so the face and armour passes can load it
instead of rebuilding the human every time.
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

P = "bl_ext.blender_org.mpfb"
HS = sys.modules[P + ".services.humanservice"].HumanService
TS = sys.modules[P + ".services.targetservice"].TargetService

TMP = r"C:\Users\swarn\AppData\Local\Temp\opencode"
WORK = r"C:\My Projects\Chaos Doom\game\ArtSource\work"
os.makedirs(WORK, exist_ok=True)


def set_in(node, name, value):
    if name in node.inputs:
        node.inputs[name].default_value = value
        return True
    return False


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


# ---------------------------------------------------------------- scene reset
H.reset_scene()
scene = bpy.context.scene

# ------------------------------------------------------------------- macros
MACRO = {
    "gender": 1.0,
    "age": 0.46,
    "muscle": 0.95,
    "weight": 0.78,
    "height": 0.72,
    "proportions": 0.58,
    "cupsize": 0.0,
    "firmness": 0.0,
    "race": {"asian": 0.04, "caucasian": 0.86, "african": 0.10},
}
human = HS.create_human(mask_helpers=True, detailed_helpers=True,
                        extra_vertex_groups=True, feet_on_ground=True,
                        scale=0.1, macro_detail_dict=MACRO)
human.name = "Rook_Body"
print("[mh] created", len(human.data.vertices))

# ------------------------------------------------------- character targets
TARGETS = {
    "head-rectangular": 1.00,
    "head-scale-horiz-incr": 0.45,
    "head-fat-incr": 0.10,
    "chin-prominent-incr": 0.80,
    "chin-width-incr": 1.00,
    "chin-bones-incr": 0.70,
    "chin-triangle": 0.35,
    "forehead-temple-decr": 0.55,
    "forehead-trans-backward": 0.30,
    "eyebrows-angle-down": 0.60,
    "eyebrows-trans-forward": 0.50,
    "eyebrows-trans-down": 0.20,
    "l-eye-eyefold-down": 0.55,
    "r-eye-eyefold-down": 0.55,
    "l-eye-bag-incr": 0.35,
    "r-eye-bag-incr": 0.35,
    "l-cheek-bones-incr": 0.70,
    "r-cheek-bones-incr": 0.70,
    "l-cheek-volume-incr": 0.20,
    "r-cheek-volume-incr": 0.20,
    "nose-hump-incr": 0.70,
    "nose-flaring-incr": 0.70,
    "nose-curve-convex": 0.50,
    "nose-greek-decr": 0.60,
    "nose-volume-incr": 0.55,
    "nose-scale-depth-incr": 0.45,
    "nose-width1-incr": 0.40,
    "nose-point-down": 0.30,
    "nose-septumangle-decr": 0.35,
    "mouth-angles-down": 0.40,
    "mouth-lowerlip-volume-incr": 0.20,
    "measure-neck-circ-incr": 0.85,
    "neck-scale-horiz-incr": 0.45,
    "measure-shoulder-dist-incr": 0.95,
    "torso-muscle-pectoral-incr": 0.90,
    "torso-muscle-dorsi-incr": 0.80,
    "torso-scale-depth-incr": 0.35,
    "torso-vshape-decr": 0.45,
    "measure-frontchest-dist-incr": 0.30,
    "l-upperarm-muscle-incr": 0.90,
    "r-upperarm-muscle-incr": 0.90,
    "l-upperarm-shoulder-muscle-incr": 0.85,
    "r-upperarm-shoulder-muscle-incr": 0.85,
    "measure-upperarm-circ-incr": 0.75,
    "l-lowerarm-muscle-incr": 0.70,
    "r-lowerarm-muscle-incr": 0.70,
    "l-upperleg-muscle-incr": 0.75,
    "r-upperleg-muscle-incr": 0.75,
    "measure-thigh-circ-incr": 0.65,
    "measure-calf-circ-incr": 0.55,
    "l-lowerleg-muscle-incr": 0.55,
    "r-lowerleg-muscle-incr": 0.55,
}
failed = []
for name, value in TARGETS.items():
    try:
        TS.set_target_value(human, name, value)
    except Exception as exc:
        failed.append(name)
print("[mh] targets", len(TARGETS) - len(failed), "of", len(TARGETS), "failed:", failed)

# ------------------------------------------------------------------- eyes
# Eyeball centres come from the MakeHuman helper groups, read off the deformed
# mesh, so the "Hide helpers" mask has to be paused while we measure.
eye_data = []
mask_mod = next((m for m in human.modifiers if m.type == 'MASK'), None)
if mask_mod:
    mask_mod.show_viewport = False
dg = bpy.context.evaluated_depsgraph_get()
ev = human.evaluated_get(dg)
for side, label in (("l", "L"), ("r", "R")):
    vg = ev.vertex_groups.get("helper-%s-eye" % side)
    if vg is None:
        print("[mh] no eye group", side)
        continue
    idx = vg.index
    pts = []
    for v in ev.data.vertices:
        for g in v.groups:
            if g.group == idx and g.weight > 0.5:
                pts.append(human.matrix_world @ v.co)
                break
    if not pts:
        print("[mh] empty eye group", side)
        continue
    centre = Vector((sum(p.x for p in pts) / len(pts),
                     sum(p.y for p in pts) / len(pts),
                     sum(p.z for p in pts) / len(pts)))
    radius = max((p - centre).length for p in pts)
    eye_data.append((label, centre, radius))
    print("[mh] eye", side, "centre", tuple(round(c, 4) for c in centre), "r", round(radius, 4))
if mask_mod:
    mask_mod.show_viewport = True

# ------------------------------------------------------- bake evaluated mesh
dg = bpy.context.evaluated_depsgraph_get()
baked = bpy.data.meshes.new_from_object(human.evaluated_get(dg), depsgraph=dg,
                                        preserve_all_data_layers=True)
old = human.data
human.shape_key_clear()
human.data = baked
bpy.data.meshes.remove(old)
baked.name = "Rook_BodyMesh"
print("[mh] baked verts", len(baked.vertices), "dims", tuple(round(v, 3) for v in human.dimensions))
for g in list(human.vertex_groups):
    if g.name.startswith("helper-"):
        human.vertex_groups.remove(g)

# ---------------------------------------------------------- refine the head
# The MakeHuman base mesh has ~7 mm faces on the head, which is far too coarse
# for a hairline or beard edge: every boundary turns into a staircase. Two
# subdivision passes on the head alone put them at ~1.8 mm.
bm = bmesh.new()
bm.from_mesh(human.data)
before = len(bm.faces)
for _ in range(2):
    faces = [f for f in bm.faces if f.calc_center_median().z > 1.742]
    edges = set()
    for f in faces:
        edges.update(f.edges)
    bmesh.ops.subdivide_edges(bm, edges=list(edges), cuts=1, use_grid_fill=True)
bm.to_mesh(human.data)
bm.free()
for f in human.data.polygons:
    f.use_smooth = True
print("[mh] head refined %d -> %d faces" % (before, len(human.data.polygons)))

# ------------------------------------------------------------- skin material
for m in list(bpy.data.materials):
    bpy.data.materials.remove(m)

skin, nt, bsdf = new_mat("Rook_Skin")
base = bsdf.inputs["Base Color"]

noise = nt.nodes.new("ShaderNodeTexNoise")
noise.inputs["Scale"].default_value = 6.0
noise.inputs["Detail"].default_value = 6.0
noise.inputs["Roughness"].default_value = 0.55

ramp = nt.nodes.new("ShaderNodeValToRGB")
ramp.color_ramp.elements[0].position = 0.35
ramp.color_ramp.elements[0].color = (0.30, 0.178, 0.135, 1.0)
ramp.color_ramp.elements[1].position = 0.68
ramp.color_ramp.elements[1].color = (0.43, 0.275, 0.215, 1.0)
nt.links.new(noise.outputs["Fac"], ramp.inputs["Fac"])
nt.links.new(ramp.outputs["Color"], base)

pores = nt.nodes.new("ShaderNodeTexNoise")
pores.inputs["Scale"].default_value = 320.0
pores.inputs["Detail"].default_value = 3.0
bump = nt.nodes.new("ShaderNodeBump")
bump.inputs["Strength"].default_value = 0.16
bump.inputs["Distance"].default_value = 0.0008
nt.links.new(pores.outputs["Fac"], bump.inputs["Height"])
if "Normal" in bsdf.inputs:
    nt.links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])

set_in(bsdf, "Metallic", 0.0)
set_in(bsdf, "Roughness", 0.52)
set_in(bsdf, "IOR", 1.42)
set_in(bsdf, "Subsurface Weight", 0.32)
set_in(bsdf, "Subsurface Radius", (1.0, 0.32, 0.18))
set_in(bsdf, "Subsurface Scale", 0.045)
set_in(bsdf, "Specular IOR Level", 0.42)

human.data.materials.clear()
human.data.materials.append(skin)

# --------------------------------------------------------------- eye material
def eye_material(name, iris, pupil=(0.012, 0.010, 0.009)):
    mat, nt2, b2 = new_mat(name)
    set_in(b2, "Roughness", 0.08)
    set_in(b2, "Specular IOR Level", 0.6)
    b2.inputs["Base Color"].default_value = (0.86, 0.84, 0.82, 1.0)
    mat["iris"] = iris
    mat["pupil"] = pupil
    return mat


sclera = eye_material("Rook_Sclera", (0.0, 0.0, 0.0))
iris_mat = new_mat("Rook_Iris")[0]
_i_b = next(n for n in iris_mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
_i_b.inputs["Base Color"].default_value = (0.13, 0.075, 0.035, 1.0)
set_in(_i_b, "Roughness", 0.30)
pupil_mat = new_mat("Rook_Pupil")[0]
_p_b = next(n for n in pupil_mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
_p_b.inputs["Base Color"].default_value = (0.008, 0.007, 0.006, 1.0)
set_in(_p_b, "Roughness", 0.16)

def sphere_cap(name, centre, radius, half_angle_deg, mat, seg=48, rings=32):
    """A concentric spherical cap on an eyeball: iris/pupil that sit flush."""
    ob = H.ellipsoid(tuple(centre), (radius, radius, radius),
                     seg=seg, rings=rings, name=name)
    me = ob.data
    bm = bmesh.new()
    bm.from_mesh(me)
    fwd = Vector((0.0, -1.0, 0.0))
    limit = math.radians(half_angle_deg)
    kill = [f for f in bm.faces
            if f.normal.normalized().angle(fwd) > limit]
    bmesh.ops.delete(bm, geom=kill, context='FACES')
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces],
                     context='VERTS')
    bm.to_mesh(me)
    bm.free()
    me.materials.clear()
    me.materials.append(mat)
    for f in me.polygons:
        f.use_smooth = True
    return ob


for label, centre, radius in eye_data:
    r = radius * 0.90
    c = Vector(centre)
    eye = H.ellipsoid(tuple(c), (r, r, r), seg=40, rings=24, name="Eye_%s" % label)
    eye.data.materials.append(sclera)
    sphere_cap("Iris_%s" % label, c, r * 1.004, 26.0, iris_mat)
    sphere_cap("Pupil_%s" % label, c, r * 1.008, 9.0, pupil_mat, seg=40)
    print("[mh] eye built", eye.name)

# ------------------------------------------------------------------- render
H.ground_and_backdrop(scene, height=2.0)
H.studio(scene, centre=(0.0, 0.0, 1.60), key=170)
H.camera(scene, target=(0.0, 0.0, 1.865), dist=0.95, azimuth=-14, elev=2, lens=85)
H.render(os.path.join(TMP, "mk_face3.png"), res=(660, 780), samples=48, exposure=-0.3)
H.camera(scene, target=(0.0, 0.0, 1.05), dist=4.9, azimuth=-30, elev=4, lens=72)
H.render(os.path.join(TMP, "mk_body3.png"), res=(620, 900), samples=32, exposure=-0.3)

# strip staging before saving the working file
for ob in list(bpy.data.objects):
    if ob.type in {'LIGHT', 'CAMERA'} or ob.name.startswith("Stage_"):
        bpy.data.objects.remove(ob, do_unlink=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(WORK, "rook_body.blend"))
print("DONE saved", os.path.join(WORK, "rook_body.blend"))
