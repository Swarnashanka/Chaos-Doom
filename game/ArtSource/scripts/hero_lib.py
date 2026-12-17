"""Chaos Doom hero construction library.

Builds anatomically proportioned hero meshes in Blender from overlapping
volumes fused with voxel remesh, then dresses them in hard-surface armour.
Everything is metres, Z-up, figure faces -Y.
"""

import bpy
import bmesh
import math
import os
from mathutils import Vector, Euler

ART_CHARACTERS = r"C:\My Projects\Chaos Doom\game\Assets\_Project\Art\Characters"
ART_SOURCE = r"C:\My Projects\Chaos Doom\game\ArtSource"
RENDER_DIR = os.path.join(ART_SOURCE, "renders")


# ---------------------------------------------------------------- scene utils

def reset_scene():
    """Empty the scene without touching preferences or add-ons."""
    scene = bpy.context.scene
    for ob in list(bpy.data.objects):
        bpy.data.objects.remove(ob, do_unlink=True)
    for coll in (bpy.data.meshes, bpy.data.materials, bpy.data.lights,
                 bpy.data.cameras, bpy.data.images, bpy.data.worlds,
                 bpy.data.node_groups, bpy.data.curves):
        for block in list(coll):
            if block.users == 0:
                coll.remove(block)
    scene.unit_settings.system = 'METRIC'
    scene.unit_settings.length_unit = 'METERS'
    return scene


def _collect_new(before):
    return [bpy.data.objects[k] for k in bpy.data.objects.keys() if k not in before]


def select_only(objs):
    for o in bpy.data.objects:
        o.select_set(False)
    objs = [objs] if not isinstance(objs, (list, tuple)) else objs
    for o in objs:
        o.select_set(True)
    if objs:
        bpy.context.view_layer.objects.active = objs[0]
    return objs


def apply_mod(ob, name):
    select_only(ob)
    bpy.ops.object.modifier_apply(modifier=name)


def apply_transform(ob):
    select_only(ob)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)


def shade_smooth(ob):
    select_only(ob)
    bpy.ops.object.shade_smooth()


# ------------------------------------------------------------- volume shapes

def ellipsoid(loc, scale, rot=(0.0, 0.0, 0.0), seg=28, rings=16, name="vol"):
    before = set(bpy.data.objects.keys())
    bpy.ops.mesh.primitive_uv_sphere_add(
        segments=seg, ring_count=rings, radius=1.0, location=loc
    )
    ob = _collect_new(before)[0]
    ob.name = name
    ob.scale = scale
    ob.rotation_euler = Euler(rot, 'XYZ')
    apply_transform(ob)
    return ob


def capsule(p1, p2, r1, r2=None, seg=24, name="limb"):
    """Tapered capsule between two points: the workhorse for limbs."""
    p1, p2 = Vector(p1), Vector(p2)
    r2 = r1 if r2 is None else r2
    axis = p2 - p1
    length = axis.length
    mid = (p1 + p2) * 0.5
    before = set(bpy.data.objects.keys())
    bpy.ops.mesh.primitive_cone_add(
        vertices=seg, radius1=r1, radius2=r2, depth=length,
        location=mid, end_fill_type='NGON',
    )
    ob = _collect_new(before)[0]
    ob.name = name
    quat = axis.to_track_quat('Z', 'Y')
    ob.rotation_mode = 'QUATERNION'
    ob.rotation_quaternion = quat
    apply_transform(ob)
    # round the ends so joints blend after remesh
    for p, r in ((p1, r1), (p2, r2)):
        cap = ellipsoid(p, (r, r, r), seg=seg // 2, rings=8, name=name + "_cap")
        join_objects([ob, cap])
    return ob


def join_objects(objs):
    objs = [o for o in objs if o is not None]
    if len(objs) == 1:
        return objs[0]
    select_only(objs)
    bpy.ops.object.join()
    return bpy.context.view_layer.objects.active


def fuse(objs, name, voxel=0.01, smooth_iters=8, smooth_factor=0.5, subdiv=1):
    """Voxel-remesh a pile of volumes into one watertight organic mesh."""
    solid = join_objects(objs)
    solid.name = name
    rem = solid.modifiers.new("Remesh", 'REMESH')
    rem.mode = 'VOXEL'
    rem.voxel_size = voxel
    rem.use_smooth_shade = True
    apply_mod(solid, "Remesh")
    if smooth_iters:
        sm = solid.modifiers.new("Smooth", 'SMOOTH')
        sm.iterations = smooth_iters
        sm.factor = smooth_factor
        apply_mod(solid, "Smooth")
    if subdiv:
        sd = solid.modifiers.new("Subsurf", 'SUBSURF')
        sd.levels = subdiv
        sd.render_levels = subdiv
        apply_mod(solid, "Subsurf")
    shade_smooth(solid)
    return solid


# ------------------------------------------------------------ hard surface kit

def plate(loc, size, rot=(0.0, 0.0, 0.0), bevel=0.02, segments=2, name="plate"):
    before = set(bpy.data.objects.keys())
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=loc)
    ob = _collect_new(before)[0]
    ob.name = name
    ob.scale = size
    ob.rotation_euler = Euler(rot, 'XYZ')
    apply_transform(ob)
    if bevel:
        bv = ob.modifiers.new("Bevel", 'BEVEL')
        bv.width = bevel
        bv.segments = segments
        bv.limit_method = 'ANGLE'
        apply_mod(ob, "Bevel")
    return ob


def dome(loc, scale, cut=0.0, thickness=0.018, rot=(0.0, 0.0, 0.0), name="dome",
         keep_below=False):
    """Hemisphere shell with real thickness - pauldron / knee guard / beard."""
    ob = ellipsoid(loc, (1.0, 1.0, 1.0), rot=rot, seg=32, rings=20, name=name)
    me = ob.data
    bm = bmesh.new()
    bm.from_mesh(me)
    if keep_below:
        kill = [v for v in bm.verts if v.co.z > cut]
    else:
        kill = [v for v in bm.verts if v.co.z < cut]
    bmesh.ops.delete(bm, geom=kill, context='VERTS')
    bm.to_mesh(me)
    bm.free()
    ob.scale = scale
    apply_transform(ob)
    sol = ob.modifiers.new("Solidify", 'SOLIDIFY')
    sol.thickness = thickness
    sol.offset = 0.0
    apply_mod(ob, "Solidify")
    shade_smooth(ob)
    return ob


def ring(loc, radius, depth, rot=(0.0, 0.0, 0.0), verts=32, name="ring"):
    before = set(bpy.data.objects.keys())
    bpy.ops.mesh.primitive_cylinder_add(
        vertices=verts, radius=radius, depth=depth, location=loc
    )
    ob = _collect_new(before)[0]
    ob.name = name
    ob.rotation_euler = Euler(rot, 'XYZ')
    apply_transform(ob)
    return ob


def rivet(loc, r=0.016):
    return ellipsoid(loc, (r, r, r * 0.7), seg=12, rings=6, name="rivet")


def plate_chunk(body, name, box=None, sphere=None, grow=0.022, bevel=0.010,
                mat=None, smooth_shade=True, shrink=1.0):
    """Armour plate cut from the body surface with a boolean: clean rims.

    Cut first, then push the closed chunk out along its normals and bevel the
    rims. Displacing before the boolean breaks the exact solver.

    ``shrink`` scales the cutter around its centre so neighbouring plates leave
    a seam of dark undersuit between them instead of merging into one skin.
    """
    dup = body.copy()
    dup.data = body.data.copy()
    bpy.context.scene.collection.objects.link(dup)
    dup.name = name

    if sphere is not None:
        centre, scale = sphere
        cutter = ellipsoid(centre, tuple(s * shrink for s in scale),
                           seg=24, rings=14, name="cutter")
    else:
        centre, size = box
        cutter = plate(centre, tuple(s * shrink for s in size), bevel=0.0, name="cutter")

    boo = dup.modifiers.new("Cut", 'BOOLEAN')
    boo.operation = 'INTERSECT'
    boo.solver = 'EXACT'
    boo.object = cutter
    apply_mod(dup, "Cut")
    bpy.data.objects.remove(cutter, do_unlink=True)

    bm = bmesh.new()
    bm.from_mesh(dup.data)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.normal_update()
    for v in bm.verts:
        v.co += v.normal * grow
    bm.to_mesh(dup.data)
    bm.free()

    if bevel:
        bv = dup.modifiers.new("Bevel", 'BEVEL')
        bv.width = bevel
        bv.segments = 2
        bv.limit_method = 'ANGLE'
        bv.angle_limit = math.radians(40)
        apply_mod(dup, "Bevel")

    if smooth_shade:
        select_only(dup)
        try:
            bpy.ops.object.shade_auto_smooth(angle=math.radians(35))
        except Exception:
            bpy.ops.object.shade_smooth()
    if mat is not None:
        assign(dup, mat)
    return dup


def shell(src, predicate, thickness=0.012, name="shell", outward=True, grow=1.0):
    """Cut a copy of src's surface to a region and give it real thickness.

    The basis for hair, beards and form-fitting armour plates.
    """
    before = set(bpy.data.objects.keys())
    dup = src.copy()
    dup.data = src.data.copy()
    bpy.context.scene.collection.objects.link(dup)
    dup.name = name
    me = dup.data
    bm = bmesh.new()
    bm.from_mesh(me)
    kill = [v for v in bm.verts if not predicate(v.co)]
    bmesh.ops.delete(bm, geom=kill, context='VERTS')
    bm.to_mesh(me)
    bm.free()
    if grow != 1.0:
        for v in me.vertices:
            v.co *= grow
    sol = dup.modifiers.new("Solidify", 'SOLIDIFY')
    sol.thickness = thickness
    sol.offset = 1.0 if outward else 0.0
    apply_mod(dup, "Solidify")
    shade_smooth(dup)
    return dup


def metabody(name, elements, resolution=0.012, threshold=0.6, shrink=0.87):
    """Fuse a list of (loc, (sx, sy, sz)) ellipsoids through metaball blending.

    Metaball fields inflate the surface by ~15%, hence shrink.
    """
    mb = bpy.data.metaballs.new(name + "_mb")
    mb.resolution = resolution
    mb.threshold = threshold
    ob = bpy.data.objects.new(name + "_mb", mb)
    bpy.context.scene.collection.objects.link(ob)
    for loc, size in elements:
        el = mb.elements.new(type='ELLIPSOID')
        el.co = loc
        el.size_x, el.size_y, el.size_z = (s * shrink for s in size)
        el.stiffness = 2.0
    select_only(ob)
    bpy.ops.object.convert(target='MESH')
    out = bpy.context.view_layer.objects.active
    out.name = name
    return out


def rivet_line(p1, p2, count, r=0.016):
    p1, p2 = Vector(p1), Vector(p2)
    out = []
    for i in range(count):
        t = i / max(1, count - 1)
        out.append(rivet(p1.lerp(p2, t), r))
    return out


# ----------------------------------------------------------------- materials

def _bsdf(mat):
    if not mat.use_nodes:
        mat.use_nodes = True
    return next(n for n in mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')


def _noise_bump(mat, b, scale=60.0, strength=0.25, detail=8.0):
    nt = mat.node_tree
    tex = nt.nodes.new("ShaderNodeTexNoise")
    tex.inputs["Scale"].default_value = scale
    tex.inputs["Detail"].default_value = detail
    bump = nt.nodes.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = strength
    nt.links.new(tex.outputs["Fac"], bump.inputs["Height"])
    nt.links.new(bump.outputs["Normal"], b.inputs["Normal"])
    return tex


def mat_skin(name="Hero_Skin", tint=(0.44, 0.31, 0.24)):
    mat = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    b = _bsdf(mat)
    b.inputs["Base Color"].default_value = (*tint, 1.0)
    b.inputs["Roughness"].default_value = 0.48
    if "Subsurface Weight" in b.inputs:
        b.inputs["Subsurface Weight"].default_value = 0.22
        b.inputs["Subsurface Radius"].default_value = (0.36, 0.13, 0.08)
        b.inputs["Subsurface Scale"].default_value = 0.012
    b.inputs["Specular IOR Level"].default_value = 0.45
    _noise_bump(mat, b, scale=180.0, strength=0.12, detail=6.0)
    return mat


def mat_steel(name="Hero_Steel", col=(0.26, 0.27, 0.30), rough=0.34, scale=45.0):
    mat = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    b = _bsdf(mat)
    b.inputs["Base Color"].default_value = (*col, 1.0)
    b.inputs["Metallic"].default_value = 1.0
    b.inputs["Roughness"].default_value = rough
    _noise_bump(mat, b, scale=scale, strength=0.30, detail=10.0)
    return mat


def mat_paint(name, base, chip_to=(0.22, 0.23, 0.25), rough=0.45,
              grime=0.30, chip=1.0, noise_scale=6.0):
    """Painted metal: base paint, grime mottle and chipped edges to bare steel."""
    mat = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    nt = mat.node_tree
    if not mat.use_nodes:
        mat.use_nodes = True
    b = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    b.inputs["Metallic"].default_value = 0.22
    b.inputs["Roughness"].default_value = rough

    # grime mottle
    tex = nt.nodes.new("ShaderNodeTexNoise")
    tex.inputs["Scale"].default_value = noise_scale
    tex.inputs["Detail"].default_value = 8.0
    tex.inputs["Roughness"].default_value = 0.6

    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = 0.34
    ramp.color_ramp.elements[1].position = 0.72
    nt.links.new(tex.outputs["Fac"], ramp.inputs["Fac"])

    amt = nt.nodes.new("ShaderNodeMath")
    amt.operation = 'MULTIPLY'
    amt.inputs[1].default_value = grime
    nt.links.new(ramp.outputs["Color"], amt.inputs[0])

    dark = nt.nodes.new("ShaderNodeMixRGB")
    dark.blend_type = 'MULTIPLY'
    dark.inputs["Color1"].default_value = (*base, 1.0)
    dark.inputs["Color2"].default_value = (0.55, 0.50, 0.46, 1.0)
    nt.links.new(amt.outputs["Value"], dark.inputs["Fac"])

    # edge chips: pointiness catches bevel rims and worn corners
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    chop = nt.nodes.new("ShaderNodeValToRGB")
    chop.color_ramp.elements[0].position = 0.60
    chop.color_ramp.elements[1].position = 0.78
    nt.links.new(geo.outputs["Pointiness"], chop.inputs["Fac"])

    chipmix = nt.nodes.new("ShaderNodeMixRGB")
    chipmix.blend_type = 'MIX'
    chipmix.inputs["Fac"].default_value = chip
    chipmix.inputs["Color2"].default_value = (*chip_to, 1.0)
    nt.links.new(dark.outputs["Color"], chipmix.inputs["Color1"])
    nt.links.new(chop.outputs["Color"], chipmix.inputs["Fac"])
    nt.links.new(chipmix.outputs["Color"], b.inputs["Base Color"])

    # roughness breakup
    rmap = nt.nodes.new("ShaderNodeMapRange")
    rmap.inputs["From Min"].default_value = 0.0
    rmap.inputs["From Max"].default_value = 1.0
    rmap.inputs["To Min"].default_value = max(0.05, rough - 0.10)
    rmap.inputs["To Max"].default_value = min(0.95, rough + 0.16)
    nt.links.new(tex.outputs["Fac"], rmap.inputs["Value"])
    nt.links.new(rmap.outputs["Result"], b.inputs["Roughness"])

    bump = nt.nodes.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.22
    nt.links.new(tex.outputs["Fac"], bump.inputs["Height"])
    nt.links.new(bump.outputs["Normal"], b.inputs["Normal"])
    return mat


def mat_rubber(name="Hero_Rubber", col=(0.035, 0.035, 0.038)):
    mat = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    b = _bsdf(mat)
    b.inputs["Base Color"].default_value = (*col, 1.0)
    b.inputs["Roughness"].default_value = 0.82
    _noise_bump(mat, b, scale=120.0, strength=0.18, detail=4.0)
    return mat


def mat_emit(name, col, strength=14.0):
    mat = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    b = _bsdf(mat)
    b.inputs["Base Color"].default_value = (*col, 1.0)
    for key in ("Emission Color", "Emission"):
        if key in b.inputs:
            b.inputs[key].default_value = (*col, 1.0)
            break
    if "Emission Strength" in b.inputs:
        b.inputs["Emission Strength"].default_value = strength
    b.inputs["Roughness"].default_value = 0.25
    return mat


def mat_hair(name="Hero_Hair", col=(0.045, 0.038, 0.032)):
    mat = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    b = _bsdf(mat)
    b.inputs["Base Color"].default_value = (*col, 1.0)
    b.inputs["Roughness"].default_value = 0.62
    b.inputs["Specular IOR Level"].default_value = 0.35
    _noise_bump(mat, b, scale=260.0, strength=0.55, detail=12.0)
    return mat


def assign(ob, mat):
    ob.data.materials.clear()
    ob.data.materials.append(mat)
    return ob


# ------------------------------------------------------------------ lighting

def studio(scene, centre=(0.0, 0.0, 1.0), key=900.0, warm=(1.0, 0.86, 0.72),
           fill=(0.5, 0.66, 1.0), rim_a=(0.2, 0.8, 1.0), rim_b=(1.0, 0.42, 0.15)):
    for ob in list(bpy.data.objects):
        if ob.type == 'LIGHT':
            bpy.data.objects.remove(ob, do_unlink=True)

    def area(name, loc, energy, color, size, aim):
        data = bpy.data.lights.new(name, 'AREA')
        data.energy = energy
        data.color = color
        data.size = size
        ob = bpy.data.objects.new(name, data)
        scene.collection.objects.link(ob)
        ob.location = loc
        ob.rotation_mode = 'QUATERNION'
        ob.rotation_quaternion = (Vector(aim) - Vector(loc)).to_track_quat('-Z', 'Y')
        return ob

    c = Vector(centre)
    area("Key", (2.7, -3.6, c.z + 2.1), key, warm, 2.6, c)
    area("Fill", (-3.4, -2.8, c.z + 0.1), key * 0.26, fill, 3.4, c)
    area("RimL", (-2.6, 2.9, c.z + 1.7), key * 0.75, rim_a, 1.7, c)
    area("RimR", (2.8, 2.6, c.z + 1.2), key * 0.62, rim_b, 1.7, c)
    area("Top", (0.0, 0.5, c.z + 3.4), key * 0.34, (0.78, 0.85, 1.0), 2.4, c)


def ground_and_backdrop(scene, height=2.0, floor_col=(0.030, 0.034, 0.042)):
    for ob in list(bpy.data.objects):
        if ob.type == 'MESH' and ob.name.startswith("Stage_"):
            bpy.data.objects.remove(ob, do_unlink=True)

    before = set(bpy.data.objects.keys())
    bpy.ops.mesh.primitive_plane_add(size=30, location=(0, 0, 0))
    floor = _collect_new(before)[0]
    floor.name = "Stage_Floor"
    fm = bpy.data.materials.new("Stage_FloorMat")
    fb = _bsdf(fm)
    fb.inputs["Base Color"].default_value = (*floor_col, 1.0)
    fb.inputs["Roughness"].default_value = 0.42
    fb.inputs["Metallic"].default_value = 0.1
    floor.data.materials.append(fm)

    before = set(bpy.data.objects.keys())
    bpy.ops.mesh.primitive_plane_add(
        size=22, location=(0, 6.5, height * 0.55), rotation=(math.radians(90), 0, 0)
    )
    back = _collect_new(before)[0]
    back.name = "Stage_Back"
    bm2 = bpy.data.materials.new("Stage_BackMat")
    bb = _bsdf(bm2)
    bb.inputs["Base Color"].default_value = (0.016, 0.020, 0.028, 1.0)
    bb.inputs["Roughness"].default_value = 0.9
    back.data.materials.append(bm2)

    world = bpy.data.worlds.new("HeroWorld")
    world.use_nodes = True
    bg = world.node_tree.nodes["Background"]
    bg.inputs[0].default_value = (0.010, 0.014, 0.022, 1.0)
    bg.inputs[1].default_value = 0.30
    scene.world = world


def camera(scene, target=(0.0, 0.0, 1.05), dist=5.0, azimuth=-38.0, elev=4.0, lens=62.0):
    cam = bpy.data.objects.get("Camera")
    if cam is None:
        cd = bpy.data.cameras.new("Camera")
        cam = bpy.data.objects.new("Camera", cd)
        scene.collection.objects.link(cam)
    cam.data.lens = lens
    cam.data.sensor_width = 36
    a = math.radians(azimuth)
    e = math.radians(elev)
    cam.location = (
        math.sin(a) * dist * math.cos(e),
        -math.cos(a) * dist * math.cos(e),
        target[2] + math.sin(e) * dist,
    )
    cam.rotation_mode = 'QUATERNION'
    cam.rotation_quaternion = (
        Vector(target) - Vector(cam.location)
    ).to_track_quat('-Z', 'Y')
    scene.camera = cam
    return cam


def render(path, res=(1100, 1500), samples=96, exposure=0.1):
    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = samples
    scene.cycles.use_denoising = True
    scene.cycles.max_bounces = 8
    scene.render.resolution_x, scene.render.resolution_y = res
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = 'PNG'
    scene.render.filepath = path
    for look in ("AgX - Medium High Contrast", "AgX - Medium Contrast"):
        try:
            scene.view_settings.look = look
            break
        except Exception:
            pass
    scene.view_settings.exposure = exposure
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.render.render(write_still=True)
    return path
