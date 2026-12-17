"""Shared ROOK body stage for the MakeHuman (MPFB) pipeline.

Everything that turns a bare MPFB human into Rook's *body* lives here so the
rig-free stage (``rook_mh.py``) and the posed stage (``rook_build.py``) cannot
drift apart:

* macros + 52 character targets (heavy-set 1.99 m tank)
* eye centres read off the evaluator before the "Hide helpers" mask eats them
* baking of the evaluated mesh (targets, mask, and any armature pose)
* a denser head so the hairline and beard edges do not turn into staircases
* skin, sclera, iris and pupil materials plus the eyeball geometry
"""

import math

import bmesh
import bpy
from mathutils import Vector

import hero_lib as H

P = "bl_ext.blender_org.mpfb"
HS = __import__(P + ".services.humanservice", fromlist=["HumanService"]).HumanService
TS = __import__(P + ".services.targetservice", fromlist=["TargetService"]).TargetService

# ------------------------------------------------------------------ character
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


# --------------------------------------------------------------------- helpers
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


# ------------------------------------------------------------------ body build
def create_body(name="Rook_Body"):
    """Fresh MPFB human with Rook's macros and targets, still fully riggable.

    Returns ``(body, eye_data)`` where each eye entry is ``(label, centre, r)``
    measured in world space on the evaluated mesh.
    """
    human = HS.create_human(mask_helpers=True, detailed_helpers=True,
                            extra_vertex_groups=True, feet_on_ground=True,
                            scale=0.1, macro_detail_dict=MACRO)
    human.name = name
    print("[mh] created", len(human.data.vertices), "verts")

    failed = []
    for target, value in TARGETS.items():
        try:
            TS.set_target_value(human, target, value)
        except Exception:
            failed.append(target)
    print("[mh] targets", len(TARGETS) - len(failed), "of", len(TARGETS),
          "failed:", failed)

    # The eyeball helper geometry is deleted by MPFB's "Hide helpers" mask, so
    # pause the mask while the centres are measured.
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
        pts = []
        for v in ev.data.vertices:
            for g in v.groups:
                if g.group == vg.index and g.weight > 0.5:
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
        print("[mh] eye", side, "centre", tuple(round(c, 4) for c in centre),
              "r", round(radius, 4))
    if mask_mod:
        mask_mod.show_viewport = True
    return human, eye_data


def bake_body(human):
    """Collapse shape keys, mask and armature pose into plain mesh data."""
    dg = bpy.context.evaluated_depsgraph_get()
    baked = bpy.data.meshes.new_from_object(human.evaluated_get(dg),
                                            depsgraph=dg,
                                            preserve_all_data_layers=True)
    old = human.data
    human.shape_key_clear()
    human.modifiers.clear()
    human.data = baked
    bpy.data.meshes.remove(old)
    baked.name = human.name + "Mesh"
    print("[mh] baked verts", len(baked.vertices),
          "dims", tuple(round(v, 3) for v in human.dimensions))
    return human


def strip_groups(human):
    for g in list(human.vertex_groups):
        human.vertex_groups.remove(g)


def refine_head(human, cuts=2):
    """Subdivide only the head: 7 mm faces are far too coarse for a beard edge."""
    bm = bmesh.new()
    bm.from_mesh(human.data)
    before = len(bm.faces)
    for _ in range(cuts):
        faces = [f for f in bm.faces if f.calc_center_median().z > 1.742]
        edges = set()
        for f in faces:
            edges.update(f.edges)
        bmesh.ops.subdivide_edges(bm, edges=list(edges), cuts=1,
                                  use_grid_fill=True)
    bm.to_mesh(human.data)
    bm.free()
    for f in human.data.polygons:
        f.use_smooth = True
    print("[mh] head refined %d -> %d faces" % (before, len(human.data.polygons)))


# ------------------------------------------------------------------ materials
def make_skin():
    for m in list(bpy.data.materials):
        bpy.data.materials.remove(m)

    skin, nt, bsdf = new_mat("Rook_Skin")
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
    nt.links.new(ramp.outputs["Color"], bsdf.inputs["Base Color"])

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
    return skin


def make_eye_materials():
    sclera, _nt, b = new_mat("Rook_Sclera")
    set_in(b, "Roughness", 0.12)
    set_in(b, "Specular IOR Level", 0.5)
    b.inputs["Base Color"].default_value = (0.62, 0.58, 0.54, 1.0)

    iris, _nt, b = new_mat("Rook_Iris")
    b.inputs["Base Color"].default_value = (0.10, 0.055, 0.025, 1.0)
    set_in(b, "Roughness", 0.28)

    pupil, _nt, b = new_mat("Rook_Pupil")
    b.inputs["Base Color"].default_value = (0.008, 0.007, 0.006, 1.0)
    set_in(b, "Roughness", 0.16)
    return sclera, iris, pupil


def sphere_cap(name, centre, radius, half_angle_deg, mat, seg=48, rings=32):
    """A concentric spherical cap on an eyeball: an iris that sits flush."""
    ob = H.ellipsoid(tuple(centre), (radius, radius, radius),
                     seg=seg, rings=rings, name=name)
    me = ob.data
    bm = bmesh.new()
    bm.from_mesh(me)
    fwd = Vector((0.0, -1.0, 0.0))
    limit = math.radians(half_angle_deg)
    kill = [f for f in bm.faces if f.normal.normalized().angle(fwd) > limit]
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


def build_eyes(eye_data):
    sclera, iris_mat, pupil_mat = make_eye_materials()
    for label, centre, radius in eye_data:
        r = radius * 0.90
        c = Vector(centre)
        eye = H.ellipsoid(tuple(c), (r, r, r), seg=40, rings=24,
                          name="Eye_%s" % label)
        eye.data.materials.append(sclera)
        sphere_cap("Iris_%s" % label, c, r * 1.004, 30.0, iris_mat)
        sphere_cap("Pupil_%s" % label, c, r * 1.008, 11.0, pupil_mat, seg=40)
        print("[mh] eye built", eye.name)
