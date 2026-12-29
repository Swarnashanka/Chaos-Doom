"""Generates the seamless, world-tiling Riftyard arena textures.

Rift emission, void water and preview sheets are procedural and deterministic
(fixed seeds) so they can be regenerated from source without external downloads.
The environment surface maps (deck, steel, rust, container, crane, hazard) that
ship in the project are baked from CC0 ambientCG photographic sets
(MetalPlates013/006/011, Metal064, PaintedMetal009/016, CorrugatedSteel008C) as
1024 px JPG albedo/normal + 512 px PNG mask maps; the older procedural
generators remain available behind --procedural-env as a fallback.

Run from the repo root:
    python game/ArtSource/maps/riftyard_textures.py
    python game/ArtSource/maps/riftyard_textures.py --preview
    python game/ArtSource/maps/riftyard_textures.py --procedural-env

Without --procedural-env the script only refreshes the generated rift and water
maps and leaves the baked CC0 environment maps untouched.

Outputs (Assets/_Project/Art/Maps/Riftyard/Textures):
    T_Deck_Albedo/Normal/Mask        concrete armour plating (4 m tile)
    T_Steel_Albedo/Normal/Mask       painted steel panels (2 m tile)
    T_Rust_Albedo/Normal/Mask        corroded scrapyard metal (2 m tile)
    T_Container_Albedo/Normal/Mask   corrugated container skin (2 m tile, tinted per colour)
    T_Crane_Albedo/Mask              crane yellow enamel (normal reuses steel)
    T_Hazard_Albedo/Normal/Mask      chipped hazard chevrons (1.5 m tile)
    T_Rift_Albedo/Emission           rift energy strips (1 m tile)
    T_Water_Albedo/Normal            void water ripples (6 m tile)

Channel layout for Mask textures: R = metallic, G = ambient occlusion,
A = smoothness.  Normal maps are OpenGL-style (+Y up), tileable.
"""

import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT_DIR = os.path.join(
    os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))),
    "Assets", "_Project", "Art", "Maps", "Riftyard", "Textures",
)


# ---------------------------------------------------------------------------
# Noise and helper utilities
# ---------------------------------------------------------------------------

def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0 + 1e-12), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def frac(x):
    return x - np.floor(x)


def lerp(a, b, t):
    """Linear interpolation.  Scalar endpoints keep the shape of t (so masks stay
    2-D); colour endpoints (RGB vectors or HxWx3 images) promote t to HxWx1."""
    a = np.asarray(a, np.float32)
    b = np.asarray(b, np.float32)
    t = np.asarray(t, np.float32)
    if t.ndim == 2 and (a.ndim in (1, 3) or b.ndim in (1, 3)):
        t = t[..., None]
    return a + (b - a) * t


def mixc(a, b, t):
    """Mix two colours (arrays broadcastable to (..., 3)) by a scalar field."""
    t = np.asarray(t)[..., None]
    return a * (1.0 - t) + b * t


def _fade(t):
    return t * t * t * (t * (t * 6.0 - 15.0) + 10.0)


def vnoise(h, w, cy, cx, rng):
    """Tileable value noise with cy x cx lattice cells."""
    cy = max(1, int(cy))
    cx = max(1, int(cx))
    g = rng.random((cy, cx), dtype=np.float32)
    ys = (np.arange(h, dtype=np.float32) + 0.5) * cy / h
    xs = (np.arange(w, dtype=np.float32) + 0.5) * cx / w
    y0 = np.floor(ys).astype(np.int32)
    x0 = np.floor(xs).astype(np.int32)
    ty = _fade(ys - y0)[:, None]
    tx = _fade(xs - x0)[None, :]
    y0 %= cy
    x0 %= cx
    y1 = (y0 + 1) % cy
    x1 = (x0 + 1) % cx
    g00 = g[np.ix_(y0, x0)]
    g01 = g[np.ix_(y0, x1)]
    g10 = g[np.ix_(y1, x0)]
    g11 = g[np.ix_(y1, x1)]
    top = g00 + (g01 - g00) * tx
    bot = g10 + (g11 - g10) * tx
    return top + (bot - top) * ty


def fbm(h, w, base, rng, octaves=5, pers=0.5, lac=2.0, ax=1.0, ay=1.0):
    """Tileable fractal value noise in [0, 1]."""
    total = np.zeros((h, w), np.float32)
    amp = 1.0
    norm = 0.0
    c = float(base)
    limit = min(h, w) * 0.5
    for _ in range(octaves):
        cy = max(1, int(round(c * ay)))
        cx = max(1, int(round(c * ax)))
        total += amp * vnoise(h, w, cy, cx, rng)
        norm += amp
        amp *= pers
        c *= lac
        if c > limit:
            break
    return total / max(norm, 1e-6)


def ridged(h, w, base, rng, octaves=4, pers=0.5, ax=1.0, ay=1.0):
    n = fbm(h, w, base, rng, octaves, pers, ax=ax, ay=ay)
    return 1.0 - np.abs(2.0 * n - 1.0)


def voronoi(h, w, cells, rng):
    """Tileable jittered-grid Voronoi.  Returns (F1, F2, cell_id) in cell units."""
    pts = rng.random((cells, cells, 2), dtype=np.float32)
    ys = (np.arange(h, dtype=np.float32) + 0.5) * cells / h
    xs = (np.arange(w, dtype=np.float32) + 0.5) * cells / w
    gy, gx = np.meshgrid(np.floor(ys).astype(np.int32), np.floor(xs).astype(np.int32), indexing="ij")
    d1 = np.full((h, w), 9.0, np.float32)
    d2 = np.full((h, w), 9.0, np.float32)
    cid = np.zeros((h, w), np.int32)
    for oy in (-1, 0, 1):
        for ox in (-1, 0, 1):
            ny = gy + oy
            nx = gx + ox
            wy = ny % cells
            wx = nx % cells
            p = pts[wy, wx]
            dx = (nx + p[..., 0]) - xs[None, :]
            dy = (ny + p[..., 1]) - ys[:, None]
            d = np.sqrt(dx * dx + dy * dy)
            closer = d < d1
            d2 = np.where(closer, d1, np.minimum(d2, d))
            cid = np.where(closer, wy * cells + wx, cid)
            d1 = np.where(closer, d, d1)
    return d1, d2, cid


def draw_strokes(size, count, rng, min_len, max_len, width=1, val=255, blur=0.0, wander=0.35, steps=(4, 14)):
    """Draws tileable random-walk polyline strokes into a float mask [0, 1]."""
    img = Image.new("L", (size, size), 0)
    d = ImageDraw.Draw(img)
    for _ in range(count):
        x = rng.random() * size
        y = rng.random() * size
        ang = rng.random() * math.tau
        seg = rng.uniform(min_len, max_len)
        n = int(rng.integers(steps[0], steps[1] + 1))
        step = seg / n
        pts = [(x, y)]
        for _s in range(n):
            ang += rng.normal(0.0, wander)
            x += math.cos(ang) * step
            y += math.sin(ang) * step
            pts.append((x, y))
        for ox in (-size, 0, size):
            for oy in (-size, 0, size):
                d.line([(px + ox, py + oy) for px, py in pts], fill=int(val), width=width)
    if blur > 0.0:
        img = img.filter(ImageFilter.GaussianBlur(blur))
    return np.asarray(img, dtype=np.float32) / 255.0


def seam_dist_axis(size, count):
    """Distance (in UV units of the full tile) from each pixel column to the nearest
    panel seam of a `count`-panel grid."""
    t = (np.arange(size, dtype=np.float32) + 0.5) / size * count
    p = frac(t)
    return np.minimum(p, 1.0 - p) / count


def bolt_axis(size, count, margin):
    """Distance (tile UV units) along one axis to the nearest inset bolt centre."""
    t = (np.arange(size, dtype=np.float32) + 0.5) / size * count
    p = frac(t)
    return np.minimum(np.abs(p - margin), np.abs(p - (1.0 - margin))) / count


def normal_from_height(h, strength):
    """Tileable tangent-space normal map (OpenGL +Y) from a height field."""
    dx = (np.roll(h, -1, axis=1) - np.roll(h, 1, axis=1)) * 0.5
    dy = (np.roll(h, -1, axis=0) - np.roll(h, 1, axis=0)) * 0.5
    nx = -dx * strength
    ny = dy * strength
    nz = np.ones_like(h)
    ln = np.sqrt(nx * nx + ny * ny + nz * nz)
    n = np.stack([nx / ln, ny / ln, nz / ln], axis=-1)
    return n * 0.5 + 0.5


# ---------------------------------------------------------------------------
# Texture writers
# ---------------------------------------------------------------------------

SHEET = []  # preview entries: (label, rgb float array)


def _save_rgb(arr, name, preview=True):
    arr = np.clip(arr, 0.0, 1.0)
    img = Image.fromarray((arr * 255.0 + 0.5).astype(np.uint8), "RGB")
    img.save(os.path.join(OUT_DIR, name), optimize=True)
    if preview:
        SHEET.append((name[:-4], arr))
    print("wrote", name, arr.shape)


def _save_mask(metallic, ao, smoothness, name):
    rgba = np.zeros(metallic.shape + (4,), np.float32)
    rgba[..., 0] = np.clip(metallic, 0.0, 1.0)
    rgba[..., 1] = np.clip(ao, 0.0, 1.0)
    rgba[..., 2] = 0.5
    rgba[..., 3] = np.clip(smoothness, 0.0, 1.0)
    img = Image.fromarray((rgba * 255.0 + 0.5).astype(np.uint8), "RGBA")
    img.save(os.path.join(OUT_DIR, name), optimize=True)
    print("wrote", name, rgba.shape)


# ---------------------------------------------------------------------------
# 1. Deck - concrete armour plating (4 m tile, 2x2 panels, bolts, cracks, damp)
# ---------------------------------------------------------------------------

def make_deck():
    S = 1024
    rng = np.random.default_rng(1101)
    panels = 2

    xx = (np.arange(S, dtype=np.float32) + 0.5)[None, :] / S
    yy = (np.arange(S, dtype=np.float32) + 0.5)[:, None] / S
    px = frac(xx * panels)
    py = frac(yy * panels)
    pid = (np.floor(xx * panels).astype(np.int32) % panels) + panels * (np.floor(yy * panels).astype(np.int32) % panels)
    panel_tint = ((rng.random(panels * panels, dtype=np.float32) - 0.5) * 0.11)[pid]

    sd = np.minimum(seam_dist_axis(S, panels)[None, :], seam_dist_axis(S, panels)[:, None])
    seam = smoothstep(0.0062, 0.0016, sd)
    bevel = smoothstep(0.020, 0.0055, sd) * (1.0 - seam)

    bx = bolt_axis(S, panels, 0.085)
    by = bolt_axis(S, panels, 0.085)
    bd = np.sqrt(bx[None, :] ** 2 + by[:, None] ** 2)
    bolt_r = 0.0078
    bolt = smoothstep(bolt_r, bolt_r * 0.55, bd)
    bolt_ring = smoothstep(bolt_r * 2.1, bolt_r * 0.95, bd) * (1.0 - bolt)
    bolt_hi = smoothstep(bolt_r * 0.9, bolt_r * 0.15, bd)

    mottle = fbm(S, S, 4, rng, 6, 0.56)
    fine = fbm(S, S, 56, rng, 3, 0.5)
    dent = fbm(S, S, 3, rng, 4, 0.5)
    streak = 0.6 * vnoise(S, S, 1, 22, rng) + 0.4 * vnoise(S, S, 2, 70, rng)

    ad, ad2, aid = voronoi(S, S, 96, rng)
    agg_mask = smoothstep(0.36, 0.15, ad)
    agg_tone = (rng.random(96 * 96, dtype=np.float32)[aid] - 0.5)

    damp = smoothstep(0.53, 0.70, fbm(S, S, 3, rng, 4, 0.52, ax=0.8, ay=1.0))
    damp_edge = smoothstep(0.48, 0.56, fbm(S, S, 3, rng, 4, 0.52, ax=0.8, ay=1.0)) * (1.0 - damp)

    cracks = draw_strokes(S, 10, rng, 90, 420, 1, blur=0.5, wander=0.42)
    crack_soft = draw_strokes(S, 10, rng, 90, 420, 3, blur=2.4, wander=0.42)
    scuffs = draw_strokes(S, 34, rng, 14, 70, 1, blur=0.4, wander=0.10)

    rust_n = fbm(S, S, 12, rng, 4, 0.55, ax=1.0, ay=0.30)
    rust = smoothstep(0.50, 0.74, rust_n) * np.clip(bevel * 1.8 + bolt_ring * 1.5 + seam * 1.2 + 0.10 * streak, 0.0, 1.0)
    rust2 = smoothstep(0.62, 0.80, fbm(S, S, 6, rng, 4, 0.55, ax=1.2, ay=0.45)) * 0.35

    base = np.array([0.47, 0.495, 0.535], np.float32)
    col = np.broadcast_to(base, (S, S, 3)) * (1.0 + panel_tint[..., None])
    col = col * (1.0 + (mottle - 0.5)[..., None] * 0.42 + (fine - 0.5)[..., None] * 0.20 + (dent - 0.5)[..., None] * 0.18)
    agg_col = np.where(agg_tone[..., None] > 0.0,
                       np.array([0.63, 0.64, 0.66], np.float32),
                       np.array([0.29, 0.30, 0.325], np.float32))
    col = col + (agg_col - col) * ((agg_mask * np.abs(agg_tone))[..., None] * 1.15)
    # damp patches: darker, slightly blue, with a lighter mineral tide line
    col = col * (1.0 - 0.34 * damp[..., None])
    col = col + damp_edge[..., None] * 0.045
    col = col * (1.0 - 0.16 * (streak[..., None] - 0.35))
    col = col * (1.0 - 0.58 * seam[..., None])
    col = col + 0.055 * bevel[..., None]
    col = col + np.array([0.60, 0.62, 0.66], np.float32) * (scuffs[..., None] * 0.22)
    col = lerp(col, np.array([0.085, 0.085, 0.095], np.float32), cracks * 0.85)
    col = col * (1.0 - np.clip(crack_soft * 0.9, 0.0, 1.0)[..., None] * 0.30)
    rust_col = np.array([0.44, 0.255, 0.13], np.float32)
    col = lerp(col, rust_col, np.clip(rust * 0.55 + rust2, 0.0, 1.0))
    col = lerp(col, np.array([0.27, 0.29, 0.32], np.float32), bolt)
    col = col + 0.22 * bolt_hi[..., None] * bolt[..., None]

    h = (0.52 + (mottle - 0.5) * 0.10 + (fine - 0.5) * 0.10 + (dent - 0.5) * 0.07
         + agg_mask * agg_tone * 0.14 - seam * 0.46 + bevel * 0.07 + bolt * 0.40
         - cracks * 0.24 - crack_soft * 0.10 - rust * 0.04)
    nrm = normal_from_height(h, 4.2)

    metallic = 0.04 + 0.66 * bolt
    ao = np.clip(1.0 - 0.60 * seam - 0.42 * np.clip(crack_soft * 1.4, 0.0, 1.0) - 0.30 * cracks
                 - 0.18 * bolt_ring + 0.06 * bevel - 0.06 * agg_mask * np.clip(-agg_tone, 0.0, 1.0), 0.25, 1.0)
    smoothness = np.clip(0.21 + damp * 0.40 + 0.12 * bolt - 0.09 * rust - 0.05 * rust2
                         + (fine - 0.5) * 0.10 + 0.05 * bevel - 0.10 * agg_mask * np.abs(agg_tone), 0.06, 0.74)

    _save_rgb(col, "T_Deck_Albedo.png")
    _save_rgb(nrm, "T_Deck_Normal.png")
    _save_mask(metallic, ao, smoothness, "T_Deck_Mask.png")


# ---------------------------------------------------------------------------
# 2. Steel - painted steel panels, rivets, chipped paint, scratches (2 m tile)
# ---------------------------------------------------------------------------

def make_steel():
    S = 1024
    rng = np.random.default_rng(2202)
    panels = 2

    xx = (np.arange(S, dtype=np.float32) + 0.5)[None, :] / S
    yy = (np.arange(S, dtype=np.float32) + 0.5)[:, None] / S
    pid = (np.floor(xx * panels).astype(np.int32) % panels) + panels * (np.floor(yy * panels).astype(np.int32) % panels)
    panel_tint = ((rng.random(panels * panels, dtype=np.float32) - 0.5) * 0.10)[pid]

    sd = np.minimum(seam_dist_axis(S, panels)[None, :], seam_dist_axis(S, panels)[:, None])
    seam = smoothstep(0.0052, 0.0014, sd)
    bevel = smoothstep(0.016, 0.0048, sd) * (1.0 - seam)
    near_seam = smoothstep(0.060, 0.010, sd)

    # Rivet rows: 5 cm inset from every seam, spaced 25 cm.
    rx = bolt_axis(S, panels * 4, 0.14)
    ry = bolt_axis(S, panels * 4, 0.14)
    rd = np.sqrt(rx[None, :] ** 2 + ry[:, None] ** 2)
    rivet_r = 0.0062
    rivet = smoothstep(rivet_r, rivet_r * 0.55, rd) * near_seam
    rivet_ring = smoothstep(rivet_r * 2.0, rivet_r * 0.9, rd) * near_seam * (1.0 - rivet)

    brushed = vnoise(S, S, 300, 6, rng) * 0.6 + vnoise(S, S, 140, 3, rng) * 0.4
    mottle = fbm(S, S, 5, rng, 5, 0.55)
    fine = fbm(S, S, 52, rng, 3, 0.5)
    grime_streak = 0.55 * vnoise(S, S, 1, 46, rng) + 0.45 * vnoise(S, S, 2, 110, rng)

    chip_n = fbm(S, S, 26, rng, 4, 0.58)
    chip_seed = chip_n + 0.24 * near_seam + 0.10 * (mottle - 0.5) + 0.08 * rivet_ring
    chips = smoothstep(0.605, 0.665, chip_seed)
    halo = smoothstep(0.565, 0.605, chip_seed) * (1.0 - chips)

    scratches = draw_strokes(S, 46, rng, 24, 150, 1, blur=0.35, wander=0.07)
    scuff_dark = draw_strokes(S, 14, rng, 30, 90, 2, blur=1.6, wander=0.12)

    base = np.array([0.425, 0.455, 0.495], np.float32)
    col = np.broadcast_to(base, (S, S, 3)) * (1.0 + panel_tint[..., None])
    col = col * (1.0 + (mottle - 0.5)[..., None] * 0.26 + (brushed[..., None] - 0.5) * 0.13
                 + (fine[..., None] - 0.5) * 0.08)
    col = col * (1.0 - 0.20 * (grime_streak[..., None] - 0.35) * (0.45 + 0.55 * near_seam[..., None]))
    col = lerp(col, np.array([0.46, 0.255, 0.13], np.float32), halo * 0.70)
    bare = np.array([0.285, 0.30, 0.325], np.float32) * (0.9 + 0.22 * (brushed[..., None] - 0.5))
    col = lerp(col, bare, chips)
    col = col + np.array([0.62, 0.64, 0.68], np.float32) * (scratches[..., None] * 0.34)
    col = col * (1.0 - scuff_dark[..., None] * 0.22)
    col = col * (1.0 - 0.62 * seam[..., None])
    col = col + 0.07 * bevel[..., None]
    col = col + 0.02 * rivet[..., None]
    col = col * (1.0 - 0.40 * rivet_ring[..., None])

    h = (0.52 + (mottle - 0.5) * 0.06 + (brushed - 0.5) * 0.025 - seam * 0.48 + bevel * 0.07
         + rivet * 0.42 - rivet_ring * 0.12 - chips * 0.07 + scratches * 0.03)
    nrm = normal_from_height(h, 4.0)

    metallic = np.clip(lerp(0.26, 0.88, chips) + 0.45 * rivet, 0.0, 1.0)
    ao = np.clip(1.0 - 0.55 * seam - 0.22 * rivet_ring - 0.08 * chips + 0.05 * bevel, 0.3, 1.0)
    smoothness = np.clip(lerp(0.40 + 0.10 * (brushed - 0.5), 0.55, chips) - 0.10 * grime_streak
                         + 0.05 * seams_safe(seam, bevel) - 0.05 * halo, 0.12, 0.72)

    _save_rgb(col, "T_Steel_Albedo.png")
    _save_rgb(nrm, "T_Steel_Normal.png")
    _save_mask(metallic, ao, smoothness, "T_Steel_Mask.png")


def seams_safe(seam, bevel):
    return (1.0 - seam) * bevel


# ---------------------------------------------------------------------------
# 3. Rust - corroded scrapyard metal (2 m tile)
# ---------------------------------------------------------------------------

def make_rust():
    S = 512
    rng = np.random.default_rng(3303)

    n1 = fbm(S, S, 4, rng, 5, 0.56)
    n2 = fbm(S, S, 12, rng, 4, 0.55)
    n3 = fbm(S, S, 40, rng, 3, 0.5)
    rid = ridged(S, S, 8, rng, 4, 0.5)

    fd, fd2, fid = voronoi(S, S, 9, rng)
    flake_edge = smoothstep(0.16, 0.02, fd2 - fd)
    flake_tone = (rng.random(81, dtype=np.float32)[fid] - 0.5)

    pits_n = fbm(S, S, 34, rng, 3, 0.55)
    pits = smoothstep(0.655, 0.73, pits_n)
    rem = smoothstep(0.63, 0.70, fbm(S, S, 7, rng, 4, 0.55) + 0.10 * flake_tone)

    dark = np.array([0.215, 0.115, 0.065], np.float32)
    mid = np.array([0.50, 0.265, 0.115], np.float32)
    bright = np.array([0.69, 0.41, 0.18], np.float32)
    col = mixc(dark, mid, smoothstep(0.28, 0.70, n1 + 0.15 * flake_tone))
    col = lerp(col, bright, np.clip((n2 - 0.42) * 1.5, 0.0, 1.0) * 0.8)
    col = lerp(col, np.array([0.13, 0.07, 0.045], np.float32), np.clip(flake_edge * 0.75 + pits * 0.8, 0.0, 1.0))
    col = lerp(col, np.array([0.29, 0.305, 0.33], np.float32), rem * 0.9)
    col = col * (1.0 + (n3 - 0.5)[..., None] * 0.22)
    col = col * (1.0 + 0.10 * (rid[..., None] - 0.5))

    h = (0.5 + (n1 - 0.5) * 0.55 + (n2 - 0.5) * 0.30 + (n3 - 0.5) * 0.10
         - flake_edge * 0.28 - pits * 0.26 + rid * 0.10 + flake_tone * 0.08)
    nrm = normal_from_height(h, 3.6)

    metallic = lerp(0.20, 0.74, rem)
    ao = np.clip(1.0 - 0.48 * flake_edge - 0.42 * pits - 0.15 * (1.0 - rid), 0.25, 1.0)
    smoothness = np.clip(0.13 + 0.13 * n2 - 0.07 * pits + 0.32 * rem - 0.03 * flake_edge, 0.04, 0.6)

    _save_rgb(col, "T_Rust_Albedo.png")
    _save_rgb(nrm, "T_Rust_Normal.png")
    _save_mask(metallic, ao, smoothness, "T_Rust_Mask.png")


# ---------------------------------------------------------------------------
# 4. Container - corrugated painted container skin (2 m tile, tinted per colour)
# ---------------------------------------------------------------------------

def make_container():
    S = 1024
    rng = np.random.default_rng(4404)
    ribs = 8

    xx = (np.arange(S, dtype=np.float32) + 0.5)[None, :] / S
    yy = (np.arange(S, dtype=np.float32) + 0.5)[:, None] / S
    rib = 0.5 + 0.5 * np.tanh(np.sin(math.tau * xx * ribs) * 2.7)
    rib_crest = smoothstep(0.72, 0.96, rib)
    rib_valley = smoothstep(0.30, 0.04, rib)

    sdv = np.abs(frac(yy * 1.0 + 0.5) - 0.5)
    rail = smoothstep(0.030, 0.012, sdv)
    rail_edge = smoothstep(0.042, 0.026, sdv) * (1.0 - rail)

    dents = fbm(S, S, 3, rng, 4, 0.5)
    mottle = fbm(S, S, 5, rng, 5, 0.55)
    fine = fbm(S, S, 60, rng, 3, 0.5)
    streak = 0.6 * vnoise(S, S, 1, 30, rng) + 0.4 * vnoise(S, S, 2, 84, rng)

    dirt_n = fbm(S, S, 10, rng, 4, 0.58, ay=0.45)
    dirt = smoothstep(0.55, 0.78, dirt_n + 0.32 * rib_valley + 0.10 * rail_edge)
    grime = smoothstep(0.42, 0.78, 0.55 * dirt_n + 0.55 * streak) * 0.55

    chip_seed = fbm(S, S, 28, rng, 4, 0.58) + 0.13 * rib_crest + 0.10 * rail_edge + 0.06 * (mottle - 0.5)
    chips = smoothstep(0.655, 0.715, chip_seed)
    halo = smoothstep(0.615, 0.655, chip_seed) * (1.0 - chips)

    scratches = draw_strokes(S, 30, rng, 20, 110, 1, blur=0.4, wander=0.08)

    # Light neutral paint so the per-container material colour tints it cleanly.
    base = np.array([0.835, 0.845, 0.855], np.float32)
    col = np.broadcast_to(base, (S, S, 3)).copy()
    col = col * (1.0 + (mottle - 0.5)[..., None] * 0.17 + (fine - 0.5)[..., None] * 0.07
                 + (dents - 0.5)[..., None] * 0.10)
    col = col * (1.0 - 0.10 * rib_valley[..., None] - 0.06 * rail[..., None])
    col = col * (1.0 - 0.30 * grime[..., None] * (0.5 + 0.5 * rib_valley[..., None]))
    col = lerp(col, np.array([0.47, 0.40, 0.33], np.float32), dirt * 0.66)
    col = lerp(col, np.array([0.50, 0.36, 0.24], np.float32), halo * 0.55)
    col = lerp(col, np.array([0.31, 0.30, 0.30], np.float32), chips)
    col = col * (1.0 - np.clip(rail_edge * 0.5, 0.0, 1.0)[..., None] * 0.22)
    col = col + np.array([0.66, 0.67, 0.70], np.float32) * (scratches[..., None] * 0.30)
    col = col * (0.94 + 0.06 * rib[..., None])

    h = (0.42 + 0.40 * rib + (dents - 0.5) * 0.55 + (mottle - 0.5) * 0.05 - chips * 0.05
         + rail * 0.16 + (fine - 0.5) * 0.03 - scratches * 0.02)
    nrm = normal_from_height(h, 4.6)

    metallic = np.clip(lerp(0.30, 0.82, chips) + 0.10 * rail, 0.0, 1.0)
    ao = np.clip(0.60 + 0.40 * rib - 0.10 * dirt - 0.10 * grime + 0.05 * rail, 0.35, 1.0)
    smoothness = np.clip(0.335 + 0.11 * rib - 0.15 * dirt - 0.08 * grime + 0.10 * chips
                         + 0.08 * rail + (fine - 0.5) * 0.05, 0.10, 0.66)

    _save_rgb(col, "T_Container_Albedo.png")
    _save_rgb(nrm, "T_Container_Normal.png")
    _save_mask(metallic, ao, smoothness, "T_Container_Mask.png")


# ---------------------------------------------------------------------------
# 5. Crane - yellow enamel on structural steel (2 m tile, reuses steel normal)
# ---------------------------------------------------------------------------

def make_crane():
    S = 512
    rng = np.random.default_rng(5505)

    mottle = fbm(S, S, 4, rng, 5, 0.55)
    fine = fbm(S, S, 30, rng, 3, 0.5)
    streak = 0.6 * vnoise(S, S, 1, 14, rng) + 0.4 * vnoise(S, S, 2, 42, rng)
    brush = vnoise(S, S, 130, 3, rng)

    chip_seed = fbm(S, S, 15, rng, 4, 0.6) + 0.10 * (mottle - 0.5)
    chips = smoothstep(0.645, 0.705, chip_seed)
    halo = smoothstep(0.60, 0.645, chip_seed) * (1.0 - chips)
    grime = smoothstep(0.46, 0.80, streak) * 0.6
    scratches = draw_strokes(S, 24, rng, 14, 70, 1, blur=0.3, wander=0.08)

    base = np.array([0.90, 0.69, 0.20], np.float32)
    col = np.broadcast_to(base, (S, S, 3)) * (1.0 + (mottle - 0.5)[..., None] * 0.20
                                              + (brush - 0.5)[..., None] * 0.08 + (fine - 0.5)[..., None] * 0.06)
    col = col * (1.0 - 0.26 * grime[..., None])
    col = lerp(col, np.array([0.42, 0.23, 0.12], np.float32), halo * 0.72)
    col = lerp(col, np.array([0.30, 0.31, 0.335], np.float32), chips)
    col = col + np.array([0.80, 0.74, 0.55], np.float32) * (scratches[..., None] * 0.25)

    h = 0.5 + (mottle - 0.5) * 0.07 - chips * 0.07 + scratches * 0.02 + (brush - 0.5) * 0.02
    nrm = normal_from_height(h, 3.2)

    metallic = np.clip(lerp(0.22, 0.86, chips), 0.0, 1.0)
    ao = np.clip(1.0 - 0.10 * chips - 0.06 * grime, 0.5, 1.0)
    smoothness = np.clip(lerp(0.44 + 0.08 * (mottle - 0.5), 0.54, chips) - 0.15 * grime - 0.06 * halo, 0.12, 0.7)

    _save_rgb(col, "T_Crane_Albedo.png")
    _save_rgb(nrm, "T_Crane_Normal.png")
    _save_mask(metallic, ao, smoothness, "T_Crane_Mask.png")


# ---------------------------------------------------------------------------
# 6. Hazard - chipped orange/black chevrons on steel (1.5 m tile)
# ---------------------------------------------------------------------------

def make_hazard():
    S = 512
    rng = np.random.default_rng(6606)

    xx = (np.arange(S, dtype=np.float32) + 0.5)[None, :] / S
    yy = (np.arange(S, dtype=np.float32) + 0.5)[:, None] / S
    s = frac((xx + yy) * 4.0)
    stripe = smoothstep(0.485, 0.515, s) * (1.0 - smoothstep(0.985, 1.0, s))

    mottle = fbm(S, S, 4, rng, 5, 0.55)
    fine = fbm(S, S, 34, rng, 3, 0.5)
    wear_seed = fbm(S, S, 13, rng, 5, 0.6) + 0.22 * fbm(S, S, 46, rng, 3, 0.5) + 0.10 * (mottle - 0.5)
    wear = smoothstep(0.585, 0.655, wear_seed)
    halo = smoothstep(0.545, 0.585, wear_seed) * (1.0 - wear)
    grime = smoothstep(0.44, 0.78, 0.55 * fbm(S, S, 6, rng, 4, 0.55, ay=0.5) + 0.55 * vnoise(S, S, 1, 30, rng)) * 0.6
    scratches = draw_strokes(S, 26, rng, 14, 80, 1, blur=0.3, wander=0.08)

    orange = np.array([0.96, 0.47, 0.10], np.float32)
    black = np.array([0.085, 0.09, 0.10], np.float32)
    col = mixc(black, orange, stripe)
    col = col * (1.0 + (mottle[..., None] - 0.5) * 0.22 + (fine[..., None] - 0.5) * 0.10)
    col = col * (1.0 - 0.34 * grime[..., None])
    col = lerp(col, np.array([0.44, 0.24, 0.125], np.float32), halo * 0.75)
    col = lerp(col, np.array([0.31, 0.32, 0.34], np.float32), wear)
    col = col + np.array([0.70, 0.70, 0.72], np.float32) * (scratches[..., None] * 0.28)

    h = 0.52 + 0.06 * stripe + (mottle - 0.5) * 0.06 - wear * 0.12 + scratches * 0.02 + (fine - 0.5) * 0.02
    nrm = normal_from_height(h, 3.4)

    metallic = np.clip(lerp(0.16, 0.86, wear), 0.0, 1.0)
    ao = np.clip(1.0 - 0.14 * wear - 0.06 * grime, 0.5, 1.0)
    smoothness = np.clip(lerp(0.44, 0.54, wear) - 0.16 * grime + 0.05 * stripe + (fine - 0.5) * 0.05, 0.12, 0.7)

    _save_rgb(col, "T_Hazard_Albedo.png")
    _save_rgb(nrm, "T_Hazard_Normal.png")
    _save_mask(metallic, ao, smoothness, "T_Hazard_Mask.png")


# ---------------------------------------------------------------------------
# 7. Rift - cyan energy veins for the glowing strips (1 m tile)
# ---------------------------------------------------------------------------

def make_rift():
    S = 512
    rng = np.random.default_rng(7707)

    xx = (np.arange(S, dtype=np.float32) + 0.5)[None, :] / S
    yy = (np.arange(S, dtype=np.float32) + 0.5)[:, None] / S

    veins = ridged(S, S, 5, rng, 5, 0.55)
    sharp = smoothstep(0.80, 0.975, veins)
    glow = smoothstep(0.55, 0.98, veins) * 0.42
    fine = smoothstep(0.82, 0.985, ridged(S, S, 13, rng, 4, 0.5)) * 0.75

    gx = np.abs(frac(xx * 6.0 + 0.5) - 0.5)
    gy = np.abs(frac(yy * 6.0 + 0.5) - 0.5)
    grid = np.maximum(smoothstep(0.045, 0.012, gx) * (0.45 + 0.55 * vnoise(S, S, 1, 6, rng)[..., :]),
                      smoothstep(0.045, 0.012, gy) * (0.45 + 0.55 * vnoise(S, S, 6, 1, rng)))
    # pulse variation along the grid
    gd = np.sqrt((np.minimum(frac(xx * 6.0), 1.0 - frac(xx * 6.0)) / 6.0) ** 2
                 + (np.minimum(frac(yy * 6.0), 1.0 - frac(yy * 6.0)) / 6.0) ** 2)
    nodes = smoothstep(0.032, 0.008, gd)

    intensity = np.clip(np.maximum.reduce([sharp, fine, grid * 0.55, nodes]), 0.0, 1.0)

    dark = np.array([0.035, 0.095, 0.120], np.float32)
    cyan = np.array([0.42, 0.93, 1.00], np.float32)
    col = np.broadcast_to(dark, (S, S, 3)) * (0.85 + 0.30 * fbm(S, S, 6, rng, 3, 0.5)[..., None])
    col = lerp(col, cyan, np.clip(intensity * 0.9 + glow * 0.35, 0.0, 1.0))

    emis = np.zeros((S, S, 3), np.float32)
    hot = np.array([0.80, 0.985, 1.00], np.float32)
    emis += cyan * np.clip(glow * 0.55 + grid * 0.30, 0.0, 1.0)[..., None]
    emis += hot * np.clip(sharp + fine + nodes, 0.0, 1.0)[..., None]
    emis = np.clip(emis, 0.0, 1.0)

    _save_rgb(col, "T_Rift_Albedo.png")
    _save_rgb(emis, "T_Rift_Emission.png")


# ---------------------------------------------------------------------------
# 8. Water - dark void water with rippling normal (6 m tile)
# ---------------------------------------------------------------------------

def make_water():
    S = 512
    rng = np.random.default_rng(8808)

    xx = (np.arange(S, dtype=np.float32) + 0.5)[None, :] / S
    yy = (np.arange(S, dtype=np.float32) + 0.5)[:, None] / S
    tau = math.tau

    swirl = fbm(S, S, 3, rng, 4, 0.55)
    wisp = smoothstep(0.62, 0.90, ridged(S, S, 5, rng, 4, 0.5, ax=1.4, ay=0.7))
    murk = fbm(S, S, 9, rng, 3, 0.5)

    base = np.array([0.040, 0.078, 0.120], np.float32)
    col = np.broadcast_to(base, (S, S, 3)) * (0.86 + 0.28 * swirl[..., None])
    col = col + np.array([0.05, 0.15, 0.19], np.float32) * (wisp[..., None] * 0.55)
    col = col * (0.94 + 0.12 * murk[..., None])

    h = np.zeros((S, S), np.float32)
    waves = [
        (2, 0.55, 1.00, 0.3), (3, 1.85, 0.55, 1.7), (4, 0.95, 0.42, 2.9),
        (6, 2.40, 0.24, 0.8), (7, 0.20, 0.20, 4.1), (5, 1.25, 0.30, 5.3),
    ]
    for k, ang, amp, phase in waves:
        kx = k * math.cos(ang)
        ky = k * math.sin(ang)
        h += amp * np.sin(tau * (xx * kx + yy * ky) + phase)
    h = h * 0.5 + (fbm(S, S, 6, rng, 3, 0.5) - 0.5) * 1.2
    nrm = normal_from_height(h, 1.35)

    _save_rgb(col, "T_Water_Albedo.png")
    _save_rgb(nrm, "T_Water_Normal.png")


# ---------------------------------------------------------------------------
# Preview sheet
# ---------------------------------------------------------------------------

def write_preview(path):
    if not SHEET:
        return
    cell = 320
    cols = 4
    rows = int(math.ceil(len(SHEET) / cols))
    sheet = Image.new("RGB", (cell * cols, cell * rows), (14, 16, 20))
    for i, (label, arr) in enumerate(SHEET):
        img = Image.fromarray((np.clip(arr, 0, 1) * 255 + 0.5).astype(np.uint8), "RGB").resize((cell, cell), Image.LANCZOS)
        sheet.paste(img, ((i % cols) * cell, (i // cols) * cell))
    sheet.save(path)
    print("preview", path)


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    if "--procedural-env" in sys.argv:
        # Legacy flat-procedural environment set (superseded by the baked
        # ambientCG CC0 maps in the same folder).  Opt in explicitly.
        make_deck()
        make_steel()
        make_rust()
        make_container()
        make_crane()
        make_hazard()
    else:
        print("keeping baked CC0 environment maps (pass --procedural-env to overwrite them)")
    make_rift()
    make_water()
    if "--preview" in sys.argv:
        out = os.environ.get("RIFT_PREVIEW", os.path.join(os.path.dirname(OUT_DIR), "_preview"))
        os.makedirs(os.path.dirname(out), exist_ok=True)
        write_preview(out)
    print("done ->", OUT_DIR)


if __name__ == "__main__":
    main()
