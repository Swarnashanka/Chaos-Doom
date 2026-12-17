"""Stage-1 rig posing helpers: arm stance, wrist roll and finger grips.

The first relaxed stance left both hands hanging open beside the weapons, so
the mallet and shield read as floating props.  This module adds:

* ``aim`` - point a pose bone along a world-space direction (as before);
* ``roll_to`` - roll the wrist about the hand bone so the knuckle line (and
  therefore a gripped shaft, which runs parallel to the knuckles, not along
  the fingers) lines up with the weapon handle;
* ``curl`` - close the fingers and thumb around that shaft with the real
  finger bones, so the baked body mesh has actual fists;
* ``grip`` - measure where the handle passes through each fist.
"""

import math

import bpy
from mathutils import Matrix, Quaternion, Vector


def bpos(rig, name):
    return rig.matrix_world @ rig.pose.bones[name].head


def btail(rig, name):
    return rig.matrix_world @ rig.pose.bones[name].tail


def bdir(rig, name):
    return (btail(rig, name) - bpos(rig, name)).normalized()


def _rotate(rig, pbone, pivot, axis, angle):
    mw = rig.matrix_world
    q = Quaternion(Vector(axis).normalized(), angle)
    delta = (Matrix.Translation(pivot) @ q.to_matrix().to_4x4()
             @ Matrix.Translation(-pivot))
    pbone.matrix = (mw.inverted() @ delta @ mw) @ pbone.matrix
    bpy.context.view_layer.update()


def aim(rig, name, direction):
    """Point pose bone ``name`` along a world-space vector."""
    pb = rig.pose.bones[name]
    head = bpos(rig, name)
    cur = bdir(rig, name)
    q = cur.rotation_difference(Vector(direction).normalized())
    delta = (Matrix.Translation(head) @ q.to_matrix().to_4x4()
             @ Matrix.Translation(-head))
    pb.matrix = (rig.matrix_world.inverted() @ delta @ rig.matrix_world) @ pb.matrix
    bpy.context.view_layer.update()
    return q.angle * 57.2957795


def hand_frame(rig, side):
    """Return ``f, s, p, mcp`` for a posed hand.

    ``f``  wrist -> knuckle row (points the way the hand extends),
    ``s``  knuckle row, index -> little (a gripped shaft runs along this),
    ``p``  palm normal, out of the palm.
    """
    wrist = bpos(rig, "wrist." + side)
    mcp = [bpos(rig, "finger%d-1.%s" % (n, side)) for n in (2, 3, 4, 5)]
    mean = sum(mcp, Vector((0.0, 0.0, 0.0))) / 4.0
    f = (mean - wrist).normalized()
    s = mcp[3] - mcp[0]
    s = (s - f * s.dot(f)).normalized()
    p = s.cross(f).normalized()
    if side == "R":
        # the cross product mirrors: palm normal flips sign on the right hand
        p = -p
    return f, s, p, mcp


def roll_to(rig, side, rod_dir):
    """Roll the wrist about the hand axis so ``s`` lines up with ``rod_dir``.

    A gripped shaft is parallel to the knuckle row, not to the fingers, so the
    wrist has to be rolled until the knuckles face the shaft.
    """
    # the MakeHuman rig has no bone called "hand": wrist.X is the hand bone,
    # the bone between the forearm and the fingers
    pb = rig.pose.bones["wrist." + side]
    f, s, p, mcp = hand_frame(rig, side)
    g = Vector(rod_dir).normalized()
    gp = g - f * g.dot(f)
    if gp.length < 1e-4:
        return 0.0
    gp.normalize()
    ang = math.atan2(s.cross(gp).dot(f), s.dot(gp))
    _rotate(rig, pb, bpos(rig, "wrist." + side), f, ang)
    return math.degrees(ang)


def adduct(rig, side, fingers=(2, 3, 4, 5), amount=1.0):
    """Close the fingers together before curling them.

    A relaxed hand fans its fingers out; curled in that state each finger wraps
    in its own slanted plane and the fist reads as a row of separate bars.
    Each proximal phalanx is swung about its MCP joint in the plane of the
    hand until it lies parallel to the hand axis, so the four fingers curl in
    parallel planes and pack together around the grip.
    """
    f, s, p, mcp = hand_frame(rig, side)
    for n in fingers:
        name = "finger%d-1.%s" % (n, side)
        fd = bdir(rig, name)
        d = fd - s * fd.dot(s)
        if d.length < 1e-5:
            continue
        d.normalize()
        q = fd.rotation_difference(d)
        if q.angle < 1e-5:
            continue
        _rotate(rig, rig.pose.bones[name], bpos(rig, name), q.axis,
                q.angle * amount)


def curl(rig, side, fingers=(64, 86, 52)):
    """Close fingers 2-5 around the gripped shaft.

    Only the four fingers curl about ``fd x p``.  The thumb used to be turned
    about the same axis, which swings it out of the palm like a peg: its hinge
    plane is rotated 90 degrees from the fingers'.  ``fold_thumb`` handles it.
    """
    f, s, p, mcp = hand_frame(rig, side)
    for n in (2, 3, 4, 5):
        for i, deg in enumerate(fingers, start=1):
            name = "finger%d-%d.%s" % (n, i, side)
            fd = bdir(rig, name)
            axis = fd.cross(p)
            if axis.length < 1e-5:
                continue
            _rotate(rig, rig.pose.bones[name], bpos(rig, name),
                    axis.normalized(), math.radians(deg))


def _snapshot(rig, side):
    names = ["finger%d-%d.%s" % (n, i, side)
             for n in (1, 2, 3, 4, 5) for i in (1, 2, 3)]
    return {n: rig.pose.bones[n].matrix_basis.copy() for n in names}


def _restore(rig, snap):
    for n, m in snap.items():
        rig.pose.bones[n].matrix_basis = m
    bpy.context.view_layer.update()


def _solve3(a, b):
    m = [list(row) + [b[i]] for i, row in enumerate(a)]
    for i in range(3):
        p = max(range(i, 3), key=lambda r: abs(m[r][i]))
        if abs(m[p][i]) < 1e-12:
            return None
        m[i], m[p] = m[p], m[i]
        for r in range(i + 1, 3):
            f = m[r][i] / m[i][i]
            for c in range(i, 4):
                m[r][c] -= f * m[i][c]
    x = [0.0, 0.0, 0.0]
    for i in (2, 1, 0):
        x[i] = (m[i][3] - sum(m[i][j] * x[j] for j in range(i + 1, 3))) / m[i][i]
    return x


def _fit_circle(xy):
    """Least-squares circle through 2D points -> (cx, cy, r)."""
    n = len(xy)
    sx = sum(p[0] for p in xy)
    sy = sum(p[1] for p in xy)
    sxx = sum(p[0] ** 2 for p in xy)
    syy = sum(p[1] ** 2 for p in xy)
    sxy = sum(p[0] * p[1] for p in xy)
    sxz = sum(p[0] * (p[0] ** 2 + p[1] ** 2) for p in xy)
    syz = sum(p[1] * (p[0] ** 2 + p[1] ** 2) for p in xy)
    sz = sum(p[0] ** 2 + p[1] ** 2 for p in xy)
    sol = _solve3([[sxx, sxy, sx], [sxy, syy, sy], [sx, sy, n]],
                  [-sxz, -syz, -sz])
    if sol is None:
        return 0.0, 0.0, 0.0
    d, e, f = sol
    cx, cy = -d / 2.0, -e / 2.0
    return cx, cy, math.sqrt(max(cx * cx + cy * cy - f, 0.0))


def fist_axis(rig, side, pad=0.008):
    """Circle fitted to the inside of the four curled fingers.

    Returns ``(centre, s, radius)``: the shaft the closed fist actually
    encloses, its direction, and the radius left for the handle after the
    finger's own soft tissue (``pad``) is taken off.
    """
    f, s, p, mcp = hand_frame(rig, side)
    origin = sum(mcp, Vector((0.0, 0.0, 0.0))) / 4.0
    u = (f - s * f.dot(s)).normalized()
    v = s.cross(u).normalized()
    pts = []
    for n in (2, 3, 4, 5):
        pts.append(bpos(rig, "finger%d-2.%s" % (n, side)))
        pts.append(bpos(rig, "finger%d-3.%s" % (n, side)))
        pts.append(btail(rig, "finger%d-3.%s" % (n, side)))
    xy = [((q - origin).dot(u), (q - origin).dot(v)) for q in pts]
    cx, cy, r = _fit_circle(xy)
    return origin + u * cx + v * cy, s, max(r - pad, 0.004)


def grip_hand(rig, side, rod_dir, radius, pad=0.008, base=(70, 95, 58),
              thumb_out=0.012):
    """Roll, adduct and close a hand so it really holds a rod of ``radius``.

    Fixed curl angles cannot know where the fingers end up, so the handle had
    to be guessed, and it always came out either floating just outside the
    fingers or punching through the last two of them.  Here the fist is solved
    instead: the shaft is the circle fitted to the inside of the curled
    fingers, and the curl is bisected until that circle is the rod's radius.
    The rod then sits in the palm with all four fingers wrapped around it.
    """
    roll = roll_to(rig, side, rod_dir)
    adduct(rig, side)
    snap = _snapshot(rig, side)
    lo, hi, best = 0.50, 1.50, None
    for _ in range(13):
        k = 0.5 * (lo + hi)
        _restore(rig, snap)
        curl(rig, side, tuple(a * k for a in base))
        c, s, r = fist_axis(rig, side, pad)
        err = abs(r - radius)
        if best is None or err < best[3]:
            best = (c, s, r, err, k)
        if r > radius:
            lo = k                      # too open: curl further
        else:
            hi = k
    k = best[4]
    _restore(rig, snap)
    curl(rig, side, tuple(a * k for a in base))
    centre, axis, r = fist_axis(rig, side, pad)
    # thumb: comes round the rod on the index side and lies over the wrapped
    # fingers, its tip on the rod's far side just past the index knuckle fold
    tips = [btail(rig, "finger%d-3.%s" % (n, side)) for n in (2, 3, 4, 5)]
    tm = sum(tips, Vector((0.0, 0.0, 0.0))) / 4.0
    u = tm - centre
    u = u - axis * u.dot(axis)
    if u.length < 1e-4:
        u = hand_frame(rig, side)[2]
    u.normalize()
    sidx = (bpos(rig, "finger2-2." + side) - centre).dot(axis)
    target = centre + u * (radius + thumb_out) + axis * (sidx + 0.012)
    fold_thumb(rig, side, target)
    f, s, p, mcp = hand_frame(rig, side)
    return {"grip": [c for c in centre], "axis": [c for c in axis],
            "palm": [c for c in p], "fingers": [c for c in f],
            "radius": r, "curl": k, "roll": roll}


def fold_thumb(rig, side, target, steps=(38, 44, 32)):
    """CCD the thumb chain at ``target`` so it folds against the grip.

    Rotating the thumb about the fingers' curl axis (``fd x p``) swings it out
    of the palm like a peg: the thumb's flexion plane is not the finger plane.
    Aiming the three thumb bones at a point on the far side of the handle
    instead gives the natural folded thumb, with the joint steps clamped so no
    single joint snaps.
    """
    names = ["finger1-%d.%s" % (i, side) for i in (1, 2, 3)]
    for name, cap in zip(names, steps):
        head = bpos(rig, name)
        fd = bdir(rig, name)
        d = Vector(target) - head
        if d.length < 1e-5:
            continue
        d.normalize()
        q = fd.rotation_difference(d)
        ang = min(q.angle, math.radians(cap))
        if ang < 1e-5:
            continue
        _rotate(rig, rig.pose.bones[name], head, q.axis, ang)

