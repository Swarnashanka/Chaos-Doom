"""ROOK stage 3: undersuit, armour, helmet, shield, mallet, jetpack.

Runs on ``rook_face.blend``, which already holds the rig-posed body: the arms
hang in a relaxed stance, so armour is fitted to the pose the hero stands in.

Two lessons from earlier passes are baked in:

* armour cut from the whole body cross-section inflates into a balloon, so only
  the front and back torso shells are cut from the body surface; limbs get
  explicit rings aligned to the measured limb axis;
* every helper places its geometry in ``ob.location``/rotation, so the mesh is
  merged through ``matrix_world`` - merging raw mesh data piled every part on
  the origin.
"""

import json
import math
import os
import sys

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

sys.path.insert(0, r"C:\My Projects\Chaos Doom\game\ArtSource\scripts")
import importlib

import hero_lib
importlib.reload(hero_lib)
import hero_lib as H

TMP = r"C:\Users\swarn\AppData\Local\Temp\opencode"
WORK = r"C:\My Projects\Chaos Doom\game\ArtSource\work"

bpy.ops.wm.open_mainfile(filepath=os.path.join(WORK, "rook_face.blend"))
scene = bpy.context.scene
body = bpy.data.objects["Rook_Body"]


# --------------------------------------------------------- MCP-safe operators
def _bake_mod(ob, name):
    dg = bpy.context.evaluated_depsgraph_get()
    baked = bpy.data.meshes.new_from_object(ob.evaluated_get(dg), depsgraph=dg,
                                            preserve_all_data_layers=True)
    ob.modifiers.clear()
    old = ob.data
    ob.data = baked
    bpy.data.meshes.remove(old)
    baked.name = ob.name + "_mesh"


def _smooth(ob):
    for f in ob.data.polygons:
        f.use_smooth = True


H.apply_mod = _bake_mod
H.shade_smooth = _smooth


def _bevel_sharp(ob, width, angle_deg=55.0, segments=2):
    """Bevel the rim of a shell, not every facet of its surface."""
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bm.edges.ensure_lookup_table()
    limit = math.radians(angle_deg)
    rim = [e for e in bm.edges
           if len(e.link_faces) == 2 and e.calc_face_angle(0.0) > limit]
    if rim:
        bmesh.ops.bevel(bm, geom=rim, offset=width, segments=segments,
                        profile=0.5, affect='EDGES', clamp_overlap=True)
    bm.to_mesh(ob.data)
    bm.free()


def plate_chunk(src, name, box, grow=0.014, bevel=0.006, mat=None, shrink=1.0,
                thickness=0.014, hint=(0.0, -0.010)):
    """Armour shell cut from the body surface with a shallow box cutter.

    Blender 5.2's EXACT solver silently returns an empty mesh on this body (the
    baked MakeHuman surface is not clean enough for it), so MANIFOLD and FLOAT
    are tried as well and the first non-empty result wins.

    ``hint`` is the axis point the shell grows away from.  It was hardcoded to
    the torso centre, which is right for chest plates but wrong for a thigh: a
    radial from (0, -0.010) points mostly sideways at x 0.15, so the cuisse grew
    outward instead of off the leg and its rim tore.
    """
    centre, size = box
    cutter = H.plate(centre, tuple(s * shrink for s in size), bevel=0.0,
                     name="cutter")
    dup = None
    for solver in ('MANIFOLD', 'FLOAT', 'EXACT'):
        if dup is not None:
            bpy.data.objects.remove(dup, do_unlink=True)
        dup = src.copy()
        dup.data = src.data.copy()
        scene.collection.objects.link(dup)
        dup.name = name
        boo = dup.modifiers.new("Cut", 'BOOLEAN')
        boo.operation = 'INTERSECT'
        boo.solver = solver
        boo.object = cutter
        _bake_mod(dup, "Cut")
        if dup.data.polygons:
            print("  [cut] %-14s %-9s %d faces" % (name, solver,
                                                   len(dup.data.polygons)))
            break
        print("  [cut] %-14s %-9s empty" % (name, solver))
    bpy.data.objects.remove(cutter, do_unlink=True)

    bm = bmesh.new()
    bm.from_mesh(dup.data)
    bm.faces.ensure_lookup_table()
    axis = Vector((hint[0], hint[1], 0.0))
    # recalc_face_normals only makes each island *self-consistent*; on an open
    # shell it happily picks the inward orientation, which leaves half the
    # breastplate shaded from behind as pale blotches.
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.normal_update()
    seen = set()
    for f in bm.faces:
        if f.index in seen:
            continue
        stack, island = [f], []
        seen.add(f.index)
        while stack:
            cur = stack.pop()
            island.append(cur)
            for e in cur.edges:
                for lf in e.link_faces:
                    if lf.index not in seen:
                        seen.add(lf.index)
                        stack.append(lf)
        acc = Vector((0.0, 0.0, 0.0))
        for g in island:
            acc += g.normal
        c = island[0].calc_center_median()
        out = Vector((c.x - axis.x, c.y - axis.y, 0.0))
        if out.length < 1e-5:
            out = Vector((0.0, -1.0, 0.0))
        if acc.dot(out) < 0.0:
            bmesh.ops.reverse_faces(bm, faces=island)
    bm.normal_update()
    # growing every vertex along its own normal pushed the cut rim out unevenly
    # and left the plate edges looking torn.  The torso is convex enough that a
    # mostly-radial push is smooth, so the cut lines stay clean.
    for v in bm.verts:
        radial = Vector((v.co.x - axis.x, v.co.y - axis.y, 0.0))
        radial = radial.normalized() if radial.length > 1e-4 else v.normal.copy()
        d = (radial * 0.72 + v.normal * 0.28).normalized()
        v.co += d * grow
    bm.to_mesh(dup.data)
    bm.free()

    if thickness:
        # A body-cut patch is a single-sided skin: with no edge it reads as
        # painted-on spandex.  Solidify gives every plate a real rim and a
        # contact shadow, which is most of what makes armour read as armour.
        sol = dup.modifiers.new("Solid", 'SOLIDIFY')
        sol.thickness = thickness
        sol.offset = 0.0
        sol.use_rim = True
        _bake_mod(dup, "Solid")

    if bevel:
        # The Bevel modifier with an angle limit bevels every pair of faces that
        # meet at more than 40 degrees.  On a body-cut shell that is hundreds of
        # tiny facets, and the overlapping flaps shadow each other: the chest
        # came out covered in camo blotches.  Bevel only the rim instead.
        _bevel_sharp(dup, bevel)
    _smooth(dup)
    if mat is not None:
        H.assign(dup, mat)
    return dup


def ellipse_ring(loc, rx, ry, depth, rot=(0.0, 0.0, 0.0), verts=40, name="band"):
    before = set(bpy.data.objects.keys())
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=1.0, depth=1.0,
                                        location=loc)
    ob = [bpy.data.objects[k] for k in bpy.data.objects.keys()
          if k not in before][0]
    ob.name = name
    ob.scale = (rx, ry, depth)
    ob.rotation_euler = Euler(rot, 'XYZ')
    H.apply_transform(ob)
    _smooth(ob)
    return ob


def limb_ring(centre, axis, radius, depth, name="band", verts=26, ry=None):
    """Cylinder wrapped around a limb, aligned to the limb axis."""
    rot = Vector(axis).to_track_quat('Z', 'Y').to_euler()
    return ellipse_ring(tuple(centre), radius, ry or radius, depth,
                        rot=tuple(rot), verts=verts, name=name)


def limb_cone(centre, axis, r_top, r_bottom, depth, verts=32, name="cone"):
    """Tapered sleeve around a limb: greaves narrow at the ankle, widen at the calf.

    ``r_top`` is the end the local +Z axis points away from, i.e. the knee/elbow
    side when ``axis`` runs down the limb.
    """
    before = set(bpy.data.objects.keys())
    bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r_top, radius2=r_bottom,
                                    depth=depth, location=tuple(centre))
    ob = [bpy.data.objects[k] for k in bpy.data.objects.keys()
          if k not in before][0]
    ob.name = name
    ob.rotation_euler = Euler(
        tuple(Vector(axis).to_track_quat('Z', 'Y').to_euler()), 'XYZ')
    H.apply_transform(ob)
    _smooth(ob)
    return ob


def limb_loft(name, sections, mat, seg=32):
    """Closed sleeve lofted through ``(centre, rx, ry)`` sections.

    A cone is circular, so on the shin it either bites into the calf or floats
    off the ankle: the calf is 14 cm across and the ankle 7 cm.  Each ring here
    is sized from the measured body section instead, which is what makes the
    greave follow the leg.
    """
    bm = bmesh.new()
    rings = []
    for centre, rx, ry in sections:
        c = Vector(centre)
        ring = []
        for i in range(seg):
            a = 2.0 * math.pi * i / seg
            ring.append(bm.verts.new((c.x + math.cos(a) * rx,
                                      c.y + math.sin(a) * ry, c.z)))
        rings.append(ring)
    for a, b in zip(rings, rings[1:]):
        for i in range(seg):
            j = (i + 1) % seg
            bm.faces.new((a[i], a[j], b[j], b[i]))
    bm.faces.new(tuple(reversed(rings[0])))
    bm.faces.new(tuple(rings[-1]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name + "_mesh")
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    scene.collection.objects.link(ob)
    ob.data.materials.append(mat)
    for p in me.polygons:
        p.use_smooth = True
    return ob


def block_loft(name, centre, stations, mat, power=5.0, frame=None):
    """Loft a rounded-square sledge head from sections along its long axis.

    ``stations`` are ``(dx, half_1, half_2)`` offsets along the local X axis.
    ``frame = (ax, ay, az)`` gives the local axes in world space; without it
    they are world X/Y/Z.  The mallet head is built in the haft's frame
    (az = haft direction) so the head sits square on the handle instead of
    staying level while the haft leans through it.
    """
    seg = 24
    c0 = Vector(centre)
    if frame is None:
        ax, ay, az = Vector((1.0, 0.0, 0.0)), Vector((0.0, 1.0, 0.0)), Vector((0.0, 0.0, 1.0))
    else:
        ax, ay, az = (Vector(v).normalized() for v in frame)
    bm = bmesh.new()
    rings = []
    for (dx, hy, hz) in stations:
        ring = []
        for i in range(seg):
            t = 2.0 * math.pi * i / seg
            c, s = math.cos(t), math.sin(t)
            sy = math.copysign(abs(c) ** (2.0 / power), c)
            sz = math.copysign(abs(s) ** (2.0 / power), s)
            p = c0 + ax * dx + ay * (hy * sy) + az * (hz * sz)
            ring.append(bm.verts.new(tuple(p)))
        rings.append(ring)
    for a, b in zip(rings, rings[1:]):
        for i in range(seg):
            j = (i + 1) % seg
            bm.faces.new((a[i], a[j], b[j], b[i]))
    bm.faces.new(tuple(rings[0]))
    bm.faces.new(tuple(reversed(rings[-1])))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name + "_mesh")
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    scene.collection.objects.link(ob)
    ob.data.materials.append(mat)
    for p in me.polygons:
        p.use_smooth = True
    return ob


def spike(name, centre, axis, r1, r2, depth, mat, verts=20):
    """Capped cone from ``centre`` along ``axis``: shield boss, spikes."""
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=verts,
                          radius1=r1, radius2=r2, depth=depth)
    rot = Vector(axis).to_track_quat('Z', 'Y').to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=rot, verts=bm.verts)
    bmesh.ops.translate(bm, vec=Vector(centre), verts=bm.verts)
    me = bpy.data.meshes.new(name + "_mesh")
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    scene.collection.objects.link(ob)
    ob.data.materials.append(mat)
    for p in me.polygons:
        p.use_smooth = True
    return ob


def boot_loft(name, cx, half_w, stations, mat):
    """Loft a shoe last from stacked rounded-rectangle sections.

    A bevelled box reads as a crate and an ellipsoid tapers to a point at the
    toe, so the boot is built the way a shoe is: sections from heel to toe with
    their own width, height and sole line.
    """
    seg = 14
    bm = bmesh.new()
    rings = []
    for (y, ws, top, bottom) in stations:
        zc = (top + bottom) * 0.5
        hh = (top - bottom) * 0.5
        ring = []
        for i in range(seg):
            t = 2.0 * math.pi * i / seg
            c, s = math.cos(t), math.sin(t)
            sx = math.copysign(abs(c) ** (2.0 / 3.2), c)
            sz = math.copysign(abs(s) ** (2.0 / 3.2), s)
            ring.append(bm.verts.new((cx + half_w * ws * sx, y,
                                      zc + hh * sz)))
        rings.append(ring)
    for a, b in zip(rings, rings[1:]):
        for i in range(seg):
            j = (i + 1) % seg
            bm.faces.new((a[i], a[j], b[j], b[i]))
    bm.faces.new(tuple(reversed(rings[0])))
    bm.faces.new(tuple(rings[-1]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name + "_mesh")
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    scene.collection.objects.link(ob)
    ob.data.materials.append(mat)
    for p in me.polygons:
        p.use_smooth = True
    return ob


def ring_tube(name, centre, axis, rx, ry, wall, depth, mat, verts=40):
    """Closed annular band: a collar that a neck passes through.

    ``ellipse_ring`` is a solid puck, so its flat cap closes the neck opening and
    a gorget built from one reads as a black plate across the shoulders.
    """
    bm = bmesh.new()
    rot = Vector(axis).to_track_quat('Z', 'Y').to_matrix().to_4x4()
    rows = []
    for (ox, oy, zoff) in ((rx, ry, depth * 0.5), (rx, ry, -depth * 0.5),
                           (rx - wall, ry - wall, -depth * 0.5),
                           (rx - wall, ry - wall, depth * 0.5)):
        row = []
        for i in range(verts):
            a = 2.0 * math.pi * i / verts
            co = Vector((math.cos(a) * ox, math.sin(a) * oy, zoff))
            row.append(bm.verts.new(rot @ co + Vector(centre)))
        rows.append(row)
    for r0, r1 in zip(rows, rows[1:] + [rows[0]]):
        for i in range(verts):
            j = (i + 1) % verts
            bm.faces.new((r0[i], r0[j], r1[j], r1[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name + "_mesh")
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    scene.collection.objects.link(ob)
    ob.data.materials.append(mat)
    for p in me.polygons:
        p.use_smooth = True
    return ob


# ------------------------------------------------------------- measurements
# These landmarks used to be hand-read off an older pose, and they had drifted:
# the shin axis sat 6.5 cm inboard of the real ankle, so every greave, cuff and
# strap hung beside its leg while the boot last itself stayed under the foot.
# They are now ray-cast from the posed body, so the armour is fitted to the mesh
# that ships and cannot drift from it again.
def _solo_body():
    for ob in scene.objects:
        ob.hide_viewport = ob is not body
    bpy.context.view_layer.update()
    return bpy.context.evaluated_depsgraph_get()


def _limb_chain(start, axis, length, ts, dg, iters=6):
    """Probe sections along a limb; each probe starts from the last measured
    centre advanced along the axis, since this pose's shield arm is abducted
    3.5 cm further than the other and a straight guess misses it."""
    v = axis.cross(Vector((0.0, 0.0, 1.0)))
    v = v.normalized() if v.length > 1e-6 else Vector((1.0, 0.0, 0.0))
    w = axis.cross(v).normalized()
    out = []
    p = start.copy()
    prev_t = 0.0
    for t in ts:
        p = p + axis * (length * (t - prev_t))
        prev_t = t
        sec = _limb(p, v, w, dg, iters)
        if sec is None:
            print("[measure] limb miss at t %.2f" % t)
            continue
        p = sec[0]
        out.append((t, sec[0], max(sec[1], sec[2])))
    return out


def _show_all():
    for ob in scene.objects:
        ob.hide_viewport = False
    bpy.context.view_layer.update()


def _slice(cx, cy, z, dg, iters=6):
    """Centroid and half-extents of the body section at height ``z``."""
    p = Vector((cx, cy, z))
    r = {}
    for _ in range(iters):
        for key, d in (("+x", Vector((1.0, 0.0, 0.0))),
                       ("-x", Vector((-1.0, 0.0, 0.0))),
                       ("+y", Vector((0.0, 1.0, 0.0))),
                       ("-y", Vector((0.0, -1.0, 0.0)))):
            hit, loc, nrm, idx, ob, mx = scene.ray_cast(dg, p, d)
            if not hit or ob is not body:
                return None
            r[key] = (loc - p).length
        p += Vector(((r["+x"] - r["-x"]) * 0.5,
                     (r["+y"] - r["-y"]) * 0.5, 0.0))
    return p, r["+x"], r["+y"]


def _limb(p, v, w, dg, iters=6):
    """Centroid and radii of the body section through ``p``, across v and w."""
    r = {}
    for _ in range(iters):
        for key, d in (("+v", v), ("-v", -v), ("+w", w), ("-w", -w)):
            hit, loc, nrm, idx, ob, mx = scene.ray_cast(dg, p, d)
            if not hit or ob is not body:
                return None
            r[key] = (loc - p).length
        p = p + v * ((r["+v"] - r["-v"]) * 0.5) \
              + w * ((r["+w"] - r["-w"]) * 0.5)
    return p, r["+v"], r["+w"]


dg = _solo_body()

LEG = {}
for side, tag in ((1, "L"), (-1, "R")):
    # every probe starts inside the shin and walks to the section centroid, so
    # it follows a leg that splays outward as it descends
    start = Vector((side * 0.20, -0.02, 0.0))
    profile = []
    for z in (0.19, 0.22, 0.26, 0.30, 0.34, 0.38, 0.42, 0.46,
              0.50, 0.54, 0.56, 0.58, 0.62, 0.66, 0.72, 0.78):
        sec = _slice(start.x, start.y, z, dg)
        if sec is None:
            print("[measure] %s leg miss at z %.2f" % (tag, z))
            continue
        c, rx, ry = sec
        start.x, start.y = c.x, c.y
        profile.append((z, c.x, c.y, rx, ry))
    LEG[tag] = {"profile": profile}


def leg_at(tag, z):
    """``(cx, cy, rx, ry)`` of the leg at height ``z``, interpolated."""
    p = LEG[tag]["profile"]
    if z <= p[0][0]:
        return p[0][1:]
    if z >= p[-1][0]:
        return p[-1][1:]
    for a, b in zip(p, p[1:]):
        if a[0] <= z <= b[0]:
            t = (z - a[0]) / (b[0] - a[0])
            return tuple(a[i] + (b[i] - a[i]) * t for i in range(1, 5))
    return p[-1][1:]


# The arm joints and the handle axis through each closed fist are written by
# rook_build.py from the real rig: the arms are no longer hanging, so the old
# straight "shoulder to guessed wrist" chain would miss them completely.
with open(os.path.join(WORK, "rook_pose.json")) as fh:
    POSE = json.load(fh)

ARM = {}
for tag in ("L", "R"):
    p = POSE[tag]
    sh, el, wr = Vector(p["shoulder"]), Vector(p["elbow"]), Vector(p["wrist"])
    up_dir = (el - sh).normalized()
    lo_dir = (wr - el).normalized()
    up = _limb_chain(sh, up_dir, (el - sh).length, (0.12, 0.40, 0.65, 0.88),
                     dg)
    lo = _limb_chain(el, lo_dir, (wr - el).length, (0.12, 0.38, 0.65, 0.88),
                     dg)
    upper = (up[-1][1] - up[0][1]).normalized()
    lower = (lo[-1][1] - lo[0][1]).normalized()
    ARM[tag] = {"shoulder": up[0][1], "elbow": el, "wrist": wr,
                "upper": upper, "lower": lower, "r_up": up, "r_lo": lo,
                "grip": Vector(p["grip"]),
                "grip_axis": Vector(p["axis"]).normalized(),
                "palm": Vector(p["palm"]).normalized()}

_show_all()

for tag in ("L", "R"):
    ax = leg_at(tag, 0.19)
    kn = leg_at(tag, 0.56)
    print("[measure] %s ankle (%.3f, %.3f) r %.3f knee (%.3f, %.3f) r %.3f"
          % (tag, ax[0], ax[1], ax[2], kn[0], kn[1], kn[2]))
    print("[measure] %s shoulder (%.3f, %.3f, %.3f) elbow (%.3f, %.3f, %.3f) wrist (%.3f, %.3f, %.3f) grip (%.3f, %.3f, %.3f)"
          % (tag, *ARM[tag]["shoulder"], *ARM[tag]["elbow"], *ARM[tag]["wrist"],
             *ARM[tag]["grip"]))
    print("[measure] %s upper r %.3f/%.3f/%.3f/%.3f  lower r %.3f/%.3f/%.3f/%.3f"
          % (tag, *[s[2] for s in ARM[tag]["r_up"]],
             *[s[2] for s in ARM[tag]["r_lo"]]))

# ---------------------------------------------------------------- materials
def paint_mat(name, base, rough=(0.52, 0.72), grime=0.24, noise=26.0,
              metallic=0.06):
    """Plain painted metal.

    ``mat_paint`` layers a generated-coordinate noise bump and mottle over the
    base colour; on the merged, decimated shell it broke into hard-edged camo
    blotches.  A clean base colour with a fixed roughness reads better at game
    scale and survives the FBX export without UVs.
    """
    del grime, noise  # kept for signature compatibility
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = next(n for n in mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    bsdf.inputs["Base Color"].default_value = (*base, 1.0)
    bsdf.inputs["Roughness"].default_value = 0.5 * (rough[0] + rough[1])
    bsdf.inputs["Metallic"].default_value = metallic
    return mat


paint = paint_mat("Rook_Orange", (0.62, 0.165, 0.020))
paint_dark = paint_mat("Rook_OrangeDark", (0.32, 0.092, 0.016))
leather = paint_mat("Rook_Leather", (0.062, 0.038, 0.020), rough=(0.70, 0.86),
                    grime=0.20, noise=40.0, metallic=0.0)
# a dark dielectric still throws a broad grazing sheen under a hot key light,
# and the boot tops read as pale grey socks until the specular is dropped
_lb = next(n for n in leather.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
_lb.inputs["Roughness"].default_value = 0.88
_lb.inputs["Specular IOR Level"].default_value = 0.22
# Shield hide: warmer and lighter than the boot leather so it holds a brown value
# instead of going blue under the cyan rim, but dark enough to stay behind the
# orange bands.
hide = paint_mat("Rook_Hide", (0.135, 0.072, 0.032), rough=(0.80, 0.90),
                 metallic=0.0)
_hb = next(n for n in hide.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
_hb.inputs["Specular IOR Level"].default_value = 0.20
steel = H.mat_steel("Rook_Steel", col=(0.30, 0.31, 0.34), rough=0.42)
# polished dark metal mirrored the studio cards and read as chrome, so the
# trim is a rougher gunmetal: it keeps its dark value under the key light
dark_steel = H.mat_steel("Rook_SteelDark", col=(0.085, 0.090, 0.100),
                         rough=0.52)
# polished steel is a mirror on a band this wide: the gorget threw the white key
# light back as a chrome smile under the chin.  Satin keeps the metal read.
satin = H.mat_steel("Rook_SteelSatin", col=(0.155, 0.160, 0.170), rough=0.64)
# a hard hat is matte plastic, not chrome: the glossy steel cap read as a
# bowling ball and hid the helmet's shape behind a highlight
helm_mat = paint_mat("Rook_Helmet", (0.052, 0.058, 0.066),
                     rough=(0.50, 0.60), metallic=0.10)
hydraulic = H.mat_steel("Rook_Hydraulic", col=(0.46, 0.44, 0.36), rough=0.18)
suit = H.mat_rubber("Rook_Suit", col=(0.030, 0.032, 0.038))
rubber = H.mat_rubber("Rook_Rubber", col=(0.014, 0.015, 0.017))
cyan = H.mat_emit("Rook_Cyan", (0.10, 0.80, 1.0), 1.6)
thruster = H.mat_emit("Rook_Thruster", (0.20, 0.90, 1.0), 9.0)
skin = bpy.data.materials["Rook_Skin"]

# ---------------------------------------------------------------- undersuit
body.data.materials.clear()
body.data.materials.append(suit)
body.data.materials.append(skin)
body.data.materials.append(rubber)
for f in body.data.polygons:
    c = f.center
    if c.z > 1.748:
        f.material_index = 1
    elif 0.86 < c.z < 1.075 and abs(c.x) > 0.185:
        # the hands stay in the suit mesh, so give them a glove material; the
        # lower bound keeps the feet out of it (they are covered by boots)
        f.material_index = 2

# --------------------------------------------------------------------- build
parts = []


def add(ob, mat, name=None):
    if name:
        ob.name = name
    H.assign(ob, mat)
    d = ob.dimensions
    if max(d) > 1.25 or len(ob.data.polygons) < 4:
        print("  !! BAD PART", ob.name, tuple(round(v, 3) for v in d),
              len(ob.data.polygons))
    parts.append(ob)
    return ob


# --- torso shells, cut shallow so they follow the body instead of ballooning
# The breastplate is narrower than the ribcage on purpose: the dark undersuit has
# to show along the flanks, otherwise the cuirass and the suit read as one
# orange jumpsuit.
add(plate_chunk(body, "chest_front",
                ((0.0, -0.110, 1.462), (0.352, 0.180, 0.310)),
                grow=0.016, bevel=0.012), paint)
add(plate_chunk(body, "chest_back",
                ((0.0, 0.060, 1.450), (0.330, 0.150, 0.320)),
                grow=0.016, bevel=0.012), paint)
# the midsection is leather, not painted plate: it is the one band that separates
# the breastplate from the tassets
add(plate_chunk(body, "belly",
                ((0.0, -0.090, 1.290), (0.300, 0.150, 0.090)),
                grow=0.012, bevel=0.009), leather)

# One smooth painted shell reads as a costume, so the cuirass is broken up the
# way a real breastplate is.  Every part of it has to sit on the *grown* chest
# surface, which is at y -0.187, not on the body underneath it.
# No medial ridge: any raised strip down the centre of a smooth chest reads as a
# zip placket or a name tag.  The dark yoke above and the waist band below frame
# the breastplate instead, which is what makes its edges legible.
add(ellipse_ring((0.0, -0.012, 1.306), 0.182, 0.170, 0.038, name="rib_band"),
    dark_steel)
# Trap plates: without them the whole band between the breastplate and the collar
# was bare dark suit, and from the front it read as a hood or a shawl rather than
# as a cuirass that continues over the shoulders.
for s in (-1, 1):
    add(plate_chunk(body, "trap_" + ("L" if s > 0 else "R"),
                    ((s * 0.090, -0.012, 1.606), (0.200, 0.320, 0.118)),
                    grow=0.032, bevel=0.010), dark_steel)
add(ring_tube("gorget", (0.0, -0.018, 1.630), (0.0, 0.0, 1.0),
              0.152, 0.140, 0.034, 0.046, satin), satin)
add(ring_tube("gorget_lip", (0.0, -0.018, 1.662), (0.0, 0.0, 1.0),
              0.134, 0.125, 0.024, 0.020, satin), satin)
# no rivets on the medial ridge: two bolts down the centre of the chest read as
# buttons on a shirt

# --- tassets: a pair of lames on each hip, not one apron across both legs
# They were 14 cm wide with their inner edges 1.3 cm from the centre line and
# the same orange as the cuisse below, which fused into a pair of briefs.  They
# now stop 2 cm short of the centre and reach the hip's outer face, so the dark
# suit shows between them and along the flank.
for i, (zc, hz, wid) in enumerate(((1.112, 0.046, 0.196),
                                   (1.050, 0.042, 0.186),
                                   (0.988, 0.038, 0.172))):
    for s, side in ((1, "L"), (-1, "R")):
        add(plate_chunk(body, "tasset_f%d_%s" % (i, side),
                        ((s * 0.108, -0.085, zc),
                         (wid, 0.130, hz * 2.0)),
                        grow=0.016 + 0.010 * i, bevel=0.007,
                        hint=(s * 0.105, -0.030)),
            paint if i % 2 == 0 else paint_dark)
for i, (zc, hz, wid) in enumerate(((1.112, 0.044, 0.180),
                                   (1.052, 0.040, 0.170))):
    for s, side in ((1, "L"), (-1, "R")):
        add(plate_chunk(body, "tasset_b%d_%s" % (i, side),
                        ((s * 0.100, 0.055, zc),
                         (wid, 0.120, hz * 2.0)),
                        grow=0.016 + 0.010 * i, bevel=0.007,
                        hint=(s * 0.100, 0.030)),
            paint_dark if i % 2 == 0 else paint)

# --- belt and buckle
add(ellipse_ring((0.0, -0.010, 1.196), 0.182, 0.132, 0.072, name="belt"),
    leather)
add(H.plate((0.0, -0.148, 1.196), (0.090, 0.030, 0.074), bevel=0.012,
            name="buckle"), steel)
add(H.plate((0.0, -0.162, 1.196), (0.044, 0.018, 0.036), bevel=0.008,
            name="buckle_plate"), dark_steel)

# --- shoulders: a cap that stops at the deltoid, with a steel lame under it.
for s in (-1, 1):
    add(H.dome((s * 0.186, -0.014, 1.524), (0.110, 0.116, 0.112), cut=0.0,
               thickness=0.014, rot=(0, s * math.radians(90), 0),
               name="pauldron"), paint)
    add(H.dome((s * 0.206, -0.012, 1.416), (0.096, 0.104, 0.058), cut=0.0,
               thickness=0.012, rot=(0, s * math.radians(90), 0),
               name="pauldron_lame"), dark_steel)

# --- arms: each ring carries the measured arm radius, and the bracer tapers
# from elbow to wrist instead of sitting on the forearm as a straight sleeve.
# The old wrist cuff was a 5.8 cm ring on a 2.7 cm wrist.
for tag, s in (("L", 1), ("R", -1)):
    a = ARM[tag]
    upper, lower = a["upper"], a["lower"]
    add(limb_ring(a["shoulder"] + upper * 0.070, upper, 0.078, 0.130,
                  name="sleeve_" + tag), paint_dark)
    add(limb_ring(a["shoulder"] + upper * 0.145, upper, 0.062, 0.060,
                  name="arm_band_" + tag), dark_steel)
    fore = a["wrist"] - a["elbow"]
    add(limb_ring(a["elbow"], lower, 0.068, 0.052,
                  name="elbow_" + tag, verts=24), dark_steel)
    add(limb_cone(a["elbow"] + fore * 0.5, lower, 0.062, 0.046,
                  fore.length, name="vambrace_" + tag), paint)
    add(limb_ring(a["wrist"], lower, 0.046, 0.044,
                  name="cuff_" + tag, verts=24), dark_steel)
    # a rib down the outside of the bracer.  With the forearms held forward
    # "outside" is no longer +-X: it is the lateral direction built from the
    # forearm axis, otherwise the rib ends up on the underside of the arm.
    outer = Vector((0.0, 0.0, 1.0)).cross(lower).normalized() * s
    Xr, Zr = outer, lower
    Yr = Zr.cross(Xr)
    rib_m = Matrix(((Xr.x, Yr.x, Zr.x), (Xr.y, Yr.y, Zr.y),
                    (Xr.z, Yr.z, Zr.z)))
    add(H.plate(tuple(a["elbow"] + fore * 0.5 + outer * 0.050),
                (0.018, 0.030, 0.150), rot=tuple(rib_m.to_euler()),
                bevel=0.005, name="vambrace_rib_" + tag), steel)

# --- legs
BODY_VS = [v.co.copy() for v in body.data.vertices]


def sleeve(name, tag, stations, mat, seg=32, bevel=0.0):
    """Closed sleeve lofted through the measured leg at each ``(z, pad)``."""
    sect = []
    for z, pad in stations:
        cx, cy, rx, ry = leg_at(tag, z)
        sect.append((Vector((cx, cy, z)), rx + pad, ry + pad))
    ob = limb_loft(name, sect, mat, seg=seg)
    if bevel:
        # only the two rims meet the wall at a sharp angle, so this chamfers the
        # ends of the sleeve and leaves the smooth surface alone
        _bevel_sharp(ob, bevel)
    return ob


def leg_band(name, tag, z, pad, depth, mat, verts=40):
    """Horizontal band whose radii are the measured leg's, plus ``pad``."""
    cx, cy, rx, ry = leg_at(tag, z)
    return ellipse_ring((cx, cy, z), rx + pad, ry + pad, depth, verts=verts,
                        name=name)


for tag, s in (("L", 1), ("R", -1)):
    kx, ky, _, _ = leg_at(tag, 0.56)
    # The cuisse is cut from the body surface rather than built as a cone: a cone
    # wide enough to cover the hip had the dark suit poking through it in ragged
    # patches.  Its cutter stops at 0.200 wide here, which is 2.5 cm short of the
    # outer thigh and left a bare strip of suit down the outside of each leg.
    add(plate_chunk(body, "thigh_" + tag,
                    ((s * 0.150, -0.040, 0.760), (0.250, 0.230, 0.320)),
                    grow=0.018, bevel=0.010,
                    hint=(s * 0.148, -0.038)), paint)
    # The strap is gone: a body-cut band standing off the plate either tore into
    # it (3 mm gap) or, pushed clear (40 mm), wrapped only the front of the thigh
    # and left a bracket-shaped flange hanging off its side.
    parts.append(H.rivet((s * 0.198, -0.126, 0.790), 0.011))
    # Knee cop: cut from the body like the cuisse, so it wraps the joint.  As a
    # half-ellipsoid parked in front of the knee its rim floated 7 cm off the
    # sides of the shin and read as a grey pebble.  It is deliberately the most
    # proud piece on the leg (36 mm) and its box is narrow enough to cut side
    # rims, otherwise it is a 17 cm grey slab across both legs.
    add(plate_chunk(body, "knee_" + tag,
                    ((kx, -0.058, 0.572), (0.100, 0.096, 0.078)),
                    grow=0.036, bevel=0.008, hint=(kx, ky)), satin)
    # Greave: two lames lofted through the real calf.  The old pairs were cones
    # on a guessed axis running knee x 0.135 to ankle x 0.155, while this leg
    # runs 0.167 to 0.220, so the greave hung up to 6.5 cm inboard of the shin
    # and the boot below it started outside the greave.  The standoff is 26-32 mm
    # and the rims are chamfered: fitted any tighter the greave read as a sock.
    add(sleeve("greave_upper_" + tag, tag,
               ((0.585, 0.022), (0.545, 0.024), (0.495, 0.024),
                (0.440, 0.024)), paint, bevel=0.007), paint)
    add(sleeve("greave_lower_" + tag, tag,
               ((0.460, 0.022), (0.410, 0.018), (0.355, 0.016),
                (0.305, 0.016)), paint, bevel=0.007), paint)
    add(leg_band("greave_seam_" + tag, tag, 0.445, 0.024, 0.026, dark_steel),
        dark_steel)
    add(leg_band("greave_rim_" + tag, tag, 0.306, 0.022, 0.020, steel), steel)

    # Boot: one lofted last, sized from the real foot, with a separate sole and
    # steel rand that overlap the upper instead of butting against it.  The pair
    # used to be leather with an orange welt and an orange toe cap, which read as
    # trainers; a thick dark sole, a steel rand and a steel toe cap read as
    # armoured boots and stop the feet shouting louder than the armour.
    foot = [c for c in BODY_VS if c.z < 0.120 and c.x * s > 0.02]
    fx0, fx1 = min(c.x for c in foot), max(c.x for c in foot)
    fy0, fy1 = min(c.y for c in foot), max(c.y for c in foot)
    fcx = (fx0 + fx1) * 0.5
    hw = (fx1 - fx0) * 0.5 + 0.008
    print("[boot] %s x %.3f..%.3f y %.3f..%.3f hw %.3f"
          % (tag, fx0, fx1, fy0, fy1, hw))
    last = [
        #   y              width  top    ground line
        (fy1 + 0.016, 0.74, 0.104, 0.000),   # heel back
        (fy1 + 0.002, 0.96, 0.166, 0.000),   # heel
        (fy1 - 0.052, 1.00, 0.190, 0.000),   # ankle
        (fy1 - 0.115, 0.99, 0.162, 0.002),   # instep
        (fy1 - 0.180, 0.96, 0.118, 0.006),   # vamp
        (fy0 + 0.048, 0.92, 0.096, 0.010),   # toe box
        (fy0 - 0.008, 0.84, 0.078, 0.014),   # toe tip
        (fy0 - 0.022, 0.62, 0.058, 0.018),   # toe spring
    ]
    upper = [(y, ws, top, bot + 0.046) for (y, ws, top, bot) in last]
    sole = [(y, ws * 1.045, bot + 0.034, 0.0) for (y, ws, top, bot) in last]
    rand = [(y, ws * 1.075, bot + 0.052, bot + 0.028)
            for (y, ws, top, bot) in last]
    add(boot_loft("sole_" + tag, fcx, hw, sole, rubber), rubber)
    # the rand is rubber too: as bare steel it caught the rim light as a glowing
    # strip round the sole and the boot looked like it had a light bar on it
    add(boot_loft("welt_" + tag, fcx, hw, rand, rubber), rubber)
    boot = add(boot_loft("boot_" + tag, fcx, hw, upper, leather), leather)
    boot.data.materials.append(steel)       # armoured toe cap
    boot.data.materials.append(dark_steel)  # heel counter
    for f in boot.data.polygons:
        c = f.center
        if c.y < fy0 + 0.078 and c.z < 0.088:
            f.material_index = 1            # steel toe cap
        elif c.y > fy1 - 0.020:
            f.material_index = 2            # heel counter
    # a raised heel block: without it the sole is a flat plank and the boot
    # reads as a slip-on
    add(H.plate((fcx, fy1 - 0.038, 0.020), (hw * 1.90, 0.088, 0.040),
                bevel=0.010, name="heel_" + tag), rubber)
    # The shaft, cuff, strap and buckle follow the measured ankle.  They used to
    # be built on a landmark 6.8 cm inboard of the boot underneath, so each leg
    # ended in two disconnected pieces: a greave in one place and a boot in
    # another, with the strap floating beside both.
    add(sleeve("boot_shaft_" + tag, tag,
               ((0.292, 0.014), (0.250, 0.014), (0.212, 0.015),
                (0.184, 0.016)), leather, bevel=0.005), leather)
    add(leg_band("boot_cuff_" + tag, tag, 0.284, 0.018, 0.038, steel), steel)
    # one strap round the ankle.  Two straight plates across the instep stood
    # 4 cm off the last on each side and read as handles bolted to the boot.
    add(leg_band("boot_strap_" + tag, tag, 0.218, 0.020, 0.040, leather),
        leather)
    # the buckle has to sit on the strap's outer face, not inside it: at the
    # strap radius only a 3 mm sliver of steel showed, reading as a speck of dirt
    acx, acy, arx, ary = leg_at(tag, 0.218)
    add(H.plate((acx + arx + 0.025, acy, 0.218),
                (0.015, 0.034, 0.046), bevel=0.006,
                name="boot_buckle_" + tag), steel)

# --- helmet: a shell of the real skull, not an ellipsoid parked on top
# An ellipsoid cap built from nominal head radii left the forehead bulging out
# in front of the rim: the skull is 3-4 cm deeper than a sphere that size, and
# the only fix was to shrink the head.  The helmet is therefore copied from the
# head surface itself, pushed out along its normals and cut on a slanted brow
# line, so it can never clip the face or float off the back of the skull.
# The hair shell is trimmed first: left whole it shows as a dark band between
# the scalp and the helmet rim.
def hull_mask(co):
    """1 on the crown, 0 under the brow line, feathered over 17 mm.

    The rim is not level: it sits at the brow at the front, arches higher over
    the ears and drops to the nape at the back.  The old straight line crossed
    the ear (which reaches z 1.885) at z 1.844, so the helmet shell copied the
    top half of both ears, pushed it 32 mm and solidified it - the crushed
    grey lump at his temple.
    """
    y, z = co.y, co.z
    line = 1.826 - 0.45 * y
    line += 0.070 * math.exp(-((y + 0.035) / 0.050) ** 2)
    t = (z - line) / 0.017
    t = 0.0 if t < 0.0 else (1.0 if t > 1.0 else t)
    return t * t * (3.0 - 2.0 * t)


def skull_shell(src, name, mask_fn, offset, mat, cutoff=0.30):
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
        v.co += v.normal * (val * offset)
    drop = [f for f in bm.faces
            if sum(mask[v.index] for v in f.verts) / len(f.verts) < cutoff]
    bmesh.ops.delete(bm, geom=drop, context='FACES')
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces],
                     context='VERTS')
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    print("[helm] shell %d faces" % len(me.polygons))
    return ob


hair = bpy.data.objects.get("Rook_Hair")
if hair:
    hbm = bmesh.new()
    hbm.from_mesh(hair.data)
    gone = [f for f in hbm.faces if f.calc_center_median().z > 1.884]
    bmesh.ops.delete(hbm, geom=gone, context='FACES')
    bmesh.ops.delete(hbm, geom=[v for v in hbm.verts if not v.link_faces],
                     context='VERTS')
    hbm.to_mesh(hair.data)
    hbm.free()
    print("[helm] hair trimmed to %d faces" % len(hair.data.polygons))

cap = skull_shell(body, "Helmet", hull_mask, 0.032, helm_mat)
# the shell inherits the face mesh density (10 k faces for a hat), so it is
# decimated before it is given thickness
_hd = cap.modifiers.new("Dec", 'DECIMATE')
_hd.ratio = 0.50
_bake_mod(cap, "Dec")
sol = cap.modifiers.new("Solidify", 'SOLIDIFY')
sol.thickness = 0.016
sol.offset = -1.0
_bake_mod(cap, "Solidify")
_smooth(cap)
add(cap, helm_mat, "Helmet")
# The brim is gone.  Every version of it - a wide plate, a narrow plate, a
# tilted plate - crossed the face at eyebrow height and read as a bar floating
# in front of the head.  The skull-fitted cap is enough helmet without it.

# --- neck guard so the helmet does not float on bare skin.  It is a hollow band,
# so the head still reads as coming out of a collar instead of sitting on a puck.
add(ring_tube("collar", (0.0, -0.010, 1.752), (0.0, 0.0, 1.0),
              0.106, 0.102, 0.030, 0.062, dark_steel), dark_steel)

# --- jetpack
add(H.plate((0.0, 0.132, 1.430), (0.260, 0.052, 0.310), bevel=0.014,
            name="pack"), steel)
for s in (-1, 1):
    add(H.ring((s * 0.082, 0.182, 1.410), 0.054, 0.390, name="tank"), paint_dark)
    add(H.dome((s * 0.082, 0.182, 1.605), (0.054, 0.054, 0.048), cut=0.0,
               thickness=0.010, name="tank_cap"), steel)
    add(H.ring((s * 0.082, 0.182, 1.196), 0.038, 0.070, name="nozzle"), steel)
    add(H.ring((s * 0.082, 0.182, 1.158), 0.028, 0.014, name="glow"), thruster)

# --- war mallet, gripped in the closed left fist.  The handle axis is the
# knuckle line measured through the fist, so the haft runs inside the curled
# fingers instead of standing on the floor beside an open hand.
hl = ARM["L"]["grip"]
shaft_dir = -ARM["L"]["grip_axis"]
# The haft runs from the pommel (t -0.05) to the head centre (t +0.50) and
# stops inside the head.  It used to run to t +0.59, poking a 18 mm stub out
# of the top of the head.
add(limb_cone(tuple(hl + shaft_dir * 0.240), shaft_dir, 0.012, 0.016, 0.580,
              verts=20, name="mallet_shaft"), dark_steel)
# 36 mm leather grip: a haft 66 mm thick is a log no hand can close on, and it
# was what left the fingers fanned around the shaft instead of wrapped.  The
# wrap bands sit flush with the solved grip radius (20 mm): proud bands cut
# across the inside of the fingers as thin stripes.
add(limb_ring(tuple(hl - shaft_dir * 0.010), shaft_dir, 0.018, 0.210, verts=20,
              name="mallet_grip"), leather)
# Two steel ferrules cap the leather grip above and below the fist.  Five
# in-between bands at 12 mm spacing read as a threaded rod.
for t in (-0.098, 0.098):
    add(limb_ring(tuple(hl + shaft_dir * t), shaft_dir, 0.0205, 0.016,
                  verts=20, name="mallet_ferrule"), dark_steel)
add(limb_ring(tuple(hl - shaft_dir * 0.128), shaft_dir, 0.026, 0.032, verts=20,
              name="mallet_pommel"), dark_steel)
add(limb_ring(tuple(hl - shaft_dir * 0.156), shaft_dir, 0.015, 0.024, verts=16,
              name="mallet_pommel_knob"), steel)
# Head: a forged sledge, not a barrel.  The earlier loft was 19 cm across in both
# axes with a wide dark centre band and orange ends, which read as a suitcase
# with handles; this one is a slim steel block with a single narrow painted band.
head_at = hl + shaft_dir * 0.500
# Head frame: the long axis is the world X direction projected square to the
# haft (so the head stays a natural horizontal sledge even though the haft
# leans 11 degrees forward), and the cross-section follows the haft.
_hz = shaft_dir.normalized()
_hx = (Vector((1.0, 0.0, 0.0)) - _hz * _hz.x).normalized()
_hy = _hz.cross(_hx)
FRAME = (_hx, _hy, _hz)
head_st = [(-0.176, 0.062, 0.062), (-0.166, 0.070, 0.070),
           (-0.120, 0.072, 0.072), (0.120, 0.072, 0.072),
           (0.166, 0.070, 0.070), (0.176, 0.062, 0.062)]
head = add(block_loft("mallet_head", tuple(head_at), head_st, steel, frame=FRAME), steel)
head.data.materials.append(dark_steel)
for f in head.data.polygons:
    if abs((f.center - head_at).dot(_hx)) > 0.138:
        f.material_index = 1            # forged collars at the striking ends
# One narrow painted band, built as its own collar.  Painting loft faces by
# centre position turned every long side face orange, because their centres all
# sit at x = 0: the head shipped as an orange toolbox with dark ends.
add(block_loft("mallet_band", tuple(head_at),
               [(-0.019, 0.0755, 0.0755), (0.019, 0.0755, 0.0755)], paint,
               frame=FRAME), paint)
# (The two circular "end rings" that used to sit near the striking faces were
# dropped: a round ring round a rounded-square head only emerges as a small
# raised rib in the middle of each flat face, like a row of slots.  The dark
# forged collars at the ends come from the head's own material split.)
# socket collar under the head, coaxial with the haft: top 10 mm is buried in
# the head so the head sits on the collar instead of on a skewed ring
add(limb_ring(tuple(head_at - _hz * 0.100), tuple(_hz), 0.034, 0.076,
              verts=24, name="mallet_collar"), dark_steel)

# --- shield on the right forearm
# It used to be an orange panel inside an even proud border with corner blocks,
# i.e. a framed signboard.  A riot shield is the opposite: one thick dark slab
# whose painted face runs almost to the edge, with the thickness of the slab
# doing the framing.  So the paint covers 90 % of the width, the border is the
# slab's own bevelled edge, and the only bright metal is the boss and the ends of
# the two reinforcement bars.
# The shield is carried in the right fist.  Its outward face is the palm
# normal of the gripping hand (so the slab always faces where the fist pushes),
# the slab is vertical, and a real handle bar runs through the closed hand
# with two brackets bolting it to the back of the slab.  The earlier pair of
# leather "straps" were rings around an imaginary horizontal forearm; the
# forearm now crosses behind the shield and the fist holds the handle.
srg = ARM["R"]["grip"]
rod = ARM["R"]["grip_axis"]
# A vertical rod gripped in a fist puts the palm normal straight out to the
# side, so the slab hung edge-on to the front camera like a narrow plank.
# The bar is round: the shield can be yawed about it, so swing the face 28
# degrees from the measured palm normal toward the front.  The handle, the
# fist and the shoulder stay exactly where the rig put them.
_palm = ARM["R"]["palm"].normalized()
_fwd = Vector((0.0, -1.0, 0.0))
_toward = _fwd - _palm * _fwd.dot(_palm)
if _toward.length > 1e-4:
    _a = math.radians(28.0)
    nrm = (_palm * math.cos(_a) + _toward.normalized() * math.sin(_a)).normalized()
else:
    nrm = _palm
_up = Vector((0.0, 0.0, 1.0))
_up = (_up - nrm * _up.dot(nrm)).normalized()
_X, _Y, _Z = -nrm, _up.cross(-nrm), _up
_sm = Matrix(((_X.x, _Y.x, _Z.x), (_X.y, _Y.y, _Z.y), (_X.z, _Y.z, _Z.z)))
shield_c = srg + nrm * 0.090


def shl(off):
    """Shield-local offset -> world, for parts rotated with the shield."""
    return tuple(shield_c + _sm @ Vector(off))


shield_rot = tuple(_sm.to_euler())
add(H.plate(shl((0.0, 0.0, 0.0)), (0.058, 0.400, 0.790), rot=shield_rot,
            bevel=0.024, segments=2, name="shield_body"), dark_steel)
# Dark leather over the steel slab.  Grey only ever read as the cyan rim light's
# colour on a surface this big and this flat; a warm dark face stays warm, and the
# orange hazard bands are what tie the shield back to the armour.
add(H.plate(shl((-0.026, 0.0, 0.004)), (0.016, 0.360, 0.728), rot=shield_rot,
            bevel=0.012, name="shield_face"), hide)
# two painted hazard bands, in the hero colour: the bare face is a grey sheet
# that reads as a blank sign, and an orange face disappeared into orange armour
for dz in (-0.256, 0.264):
    add(H.plate(shl((-0.034, 0.0, dz)), (0.014, 0.352, 0.062),
                rot=shield_rot, bevel=0.008, name="shield_band"), paint)
# rivets down both long edges: the only thing breaking up the painted face, so
# the slab reads as bolted plate rather than a painted board
for dz in (-0.318, -0.196, 0.204, 0.326):
    for dy in (-0.166, 0.166):
        parts.append(H.rivet(shl((-0.046, dy, dz)), 0.011))
# boss with a spiked centre
_boss_rot = tuple((_sm @ Matrix.Rotation(math.radians(-90), 3, 'Y')).to_euler())
add(H.dome(shl((-0.040, 0.0, 0.004)), (0.104, 0.100, 0.066), cut=0.0,
           thickness=0.014, rot=_boss_rot,
           name="shield_boss"), steel)
add(limb_ring(shl((-0.096, 0.0, 0.004)), tuple(-_X), 0.116, 0.026,
              verts=34, name="shield_boss_rim"), dark_steel)
add(spike("shield_spike", shl((-0.104, 0.0, 0.004)), tuple(nrm),
          0.032, 0.003, 0.140, steel), steel)
for i in range(8):
    a = 2.0 * math.pi * i / 8.0
    parts.append(H.rivet(shl((-0.048, math.sin(a) * 0.140,
                              math.cos(a) * 0.140 + 0.004)), 0.012))
# grip bar held in the fist (local x = +0.090 is the measured grip centre,
# the slab's inner face is at x = +0.029) and the brackets that carry it
add(limb_ring(tuple(srg), tuple(rod), 0.015, 0.250, verts=22,
              name="shield_handle"), dark_steel)
add(H.plate(shl((0.034, 0.0, 0.0)), (0.012, 0.064, 0.196), rot=shield_rot,
            bevel=0.005, name="shield_handle_plate"), dark_steel)
for t in (-0.088, 0.088):
    add(H.plate(tuple(srg + rod * t + nrm * 0.032),
                (0.066, 0.034, 0.026), rot=shield_rot, bevel=0.006,
                name="shield_handle_bracket"), dark_steel)

print("[arm] built", len(parts), "parts")


# --------------------------------------------------------------------- merge
def merge(objs, name):
    mats = []
    bm = bmesh.new()
    for ob in objs:
        if ob is None or ob.type != 'MESH':
            continue
        start = len(bm.faces)
        me = ob.data.copy()
        me.transform(ob.matrix_world)
        bm.from_mesh(me)
        bpy.data.meshes.remove(me)
        bm.faces.ensure_lookup_table()
        remap = []
        for m in ob.data.materials:
            if m is None:
                remap.append(0)
                continue
            if m not in mats:
                mats.append(m)
            remap.append(mats.index(m))
        if not remap:
            remap = [0]
        for f in bm.faces[start:]:
            src = f.material_index
            f.material_index = remap[src] if src < len(remap) else 0
    me = bpy.data.meshes.new(name + "_mesh")
    bm.to_mesh(me)
    bm.free()
    for m in mats:
        me.materials.append(m)
    out = bpy.data.objects.new(name, me)
    scene.collection.objects.link(out)
    for f in me.polygons:
        f.use_smooth = True
    return out


others = [o for o in bpy.data.objects if o.type == 'MESH' and o is not body
          and o.name.startswith(("Rook_Beard", "Rook_Moustache", "Rook_Brow",
                                 "Rook_Hair", "Eye_", "Iris_", "Pupil_"))]
merged = merge(parts + [body] + others, "Rook")
tris = sum(len(p.vertices) - 2 for p in merged.data.polygons)
print("[arm] merged %d faces, %d tris" % (len(merged.data.polygons), tris))
# The sources are kept for the LOD pass but must not render: sitting exactly on
# top of the merged copy they z-fight into the "camo blotches" that were long
# blamed on decimation.
for ob in parts + [body] + others:
    # hide_render only: hide_viewport takes the object out of the depsgraph, and
    # the LOD decimation below bakes modifiers through that depsgraph
    ob.hide_render = True

target = None  # rendering the full-resolution mesh: Collapse decimation of the
# merged multi-island mesh produced coincident faces that z-fought between
# materials and read as camo blotches all over the armour. The game-budget copy
# is decimated per part instead (see rook_export.py).
if target and tris > target:
    dec = merged.modifiers.new("Decimate", 'DECIMATE')
    dec.ratio = target / tris
    _bake_mod(merged, "Decimate")
    tris = sum(len(p.vertices) - 2 for p in merged.data.polygons)
    print("[arm] decimated to %d tris" % tris)

# ------------------------------------------------------------------- render
H.ground_and_backdrop(scene, height=2.0)
H.studio(scene, centre=(0.0, 0.0, 1.05), key=250)
# soft front fill: the helmet brim otherwise puts the whole face in shadow
fl = bpy.data.lights.new("FaceFill", 'AREA')
fl.energy = 52.0
fl.size = 2.0
fl.color = (1.0, 0.94, 0.88)
face_light = bpy.data.objects.new("FaceFill", fl)
scene.collection.objects.link(face_light)
face_light.location = (1.1, -2.6, 2.15)
face_light.rotation_mode = 'QUATERNION'
face_light.rotation_quaternion = (Vector((0.0, 0.0, 1.86))
                                  - Vector(face_light.location)).to_track_quat('-Z', 'Y')
# second fill on the shield side, otherwise the slab is lit only by the cyan rim
sl = bpy.data.lights.new("ShieldFill", 'AREA')
sl.energy = 60.0
sl.size = 2.2
sl.color = (1.0, 0.90, 0.82)
shield_light = bpy.data.objects.new("ShieldFill", sl)
scene.collection.objects.link(shield_light)
shield_light.location = (-2.8, -2.2, 1.45)
shield_light.rotation_mode = 'QUATERNION'
shield_light.rotation_quaternion = (Vector((0.0, 0.0, 1.15))
                                    - Vector(shield_light.location)).to_track_quat('-Z', 'Y')
H.camera(scene, target=(0.0, 0.0, 1.00), dist=4.6, azimuth=-32, elev=5, lens=72)
if os.environ.get("ROOK_SKIP_RENDER") != "1":
    H.render(os.path.join(TMP, "rook_mh_hero.png"), res=(760, 1020), samples=40,
             exposure=-0.15)
    H.camera(scene, target=(0.0, 0.0, 1.00), dist=4.6, azimuth=4, elev=3, lens=72)
    H.render(os.path.join(TMP, "rook_mh_front.png"), res=(700, 1020), samples=36,
             exposure=-0.15)
else:
    print("[render] skipped (ROOK_SKIP_RENDER=1)")

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(WORK, "rook_hero.blend"))
print("DONE full-res", tris if False else sum(len(p.vertices) - 2
                                              for p in merged.data.polygons))


# ------------------------------------------------------------- game LOD copy
# Collapse decimation of the *merged* mesh welds vertices between separate
# islands, which produces coincident faces that z-fight between materials.  So
# each source object is reduced on its own first, then merged.
def decimate(ob, ratio):
    # Thin ring/band parts are mostly silhouette: at a hard ratio the collapse
    # shreds them into slats and leaves holes between the strips, so anything
    # small enough to be cheap is kept whole and the budget comes out of the
    # big shells instead.
    if ratio >= 0.999 or len(ob.data.polygons) < 900:
        return
    mod = ob.modifiers.new("Dec", 'DECIMATE')
    mod.ratio = ratio
    _bake_mod(ob, "Dec")


def copy_faces(src, keep, name):
    """A copy of ``src`` holding only the faces whose centre passes ``keep``."""
    me = src.data.copy()
    ob = bpy.data.objects.new(name, me)
    scene.collection.objects.link(ob)
    # Do NOT clear and rebuild the slot list here.  Removing every slot also
    # rewrites polygon.material_index to 0, so the split body lost its skin /
    # glove assignment and the LOD head came out in the dark suit colour.
    bm = bmesh.new()
    bm.from_mesh(me)
    drop = [f for f in bm.faces if not keep(f.calc_center_median())]
    bmesh.ops.delete(bm, geom=drop, context='FACES')
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces],
                     context='VERTS')
    bm.to_mesh(me)
    bm.free()
    return ob


# The body is 55 % of the whole hero and most of it is under armour; the head
# is the part that has to survive a close-up.  Splitting at the collar line
# (hidden by the neck ring) lets each half take its own budget.
HEAD_SPLIT = 1.72
body_head = copy_faces(body, lambda c: c.z > HEAD_SPLIT, "body_head")
body_torso = copy_faces(body, lambda c: c.z <= HEAD_SPLIT, "body_torso")
decimate(body_head, 0.235)
decimate(body_torso, 0.12)
print("[lod] body head %d faces, torso %d faces" % (
    len(body_head.data.polygons), len(body_torso.data.polygons)))
body.hide_render = True
body.hide_viewport = True

ORGANIC = {"Rook_Beard", "Rook_Moustache", "Rook_Brow_L",
           "Rook_Brow_R", "Rook_Hair"}
# The beard and moustache shells are two of the heaviest objects in the hero and
# they are smooth surfaces, so they take the hardest ratios; the helmet is the
# most-looked-at part and stays above them.
LOD_RATIO = {"Rook_Beard": 0.15, "Rook_Moustache": 0.15,
             "Rook_Brow_L": 0.30, "Rook_Brow_R": 0.30, "Rook_Hair": 0.35,
             "Helmet": 0.20}
if os.environ.get("ROOK_LOD_DEBUG") == "1":
    for ob in sorted(parts + [body_head, body_torso] + others,
                     key=lambda o: -len(o.data.polygons)):
        print("[lod-dbg] %-22s %6d faces" % (ob.name, len(ob.data.polygons)))
for ob in parts + others:
    decimate(ob, LOD_RATIO.get(ob.name, 0.22 if ob.name in ORGANIC else 0.27))

game = merge(parts + [body_head, body_torso] + others, "Rook_Game")
game_tris = sum(len(p.vertices) - 2 for p in game.data.polygons)
print("[lod] game mesh %d faces, %d tris" % (len(game.data.polygons), game_tris))
merged.hide_render = True
merged.hide_viewport = True
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(WORK, "rook_game.blend"))
print("DONE game")
