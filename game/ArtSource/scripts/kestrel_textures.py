"""Bake the prototype Kestrel's packed PBR textures into Unity-ready maps.

Source : <Prototype folder>/Heroes/Kestrel.glb  (three packed 4096 PNGs)
Output : game/Assets/_Project/Art/Characters/Kestrel/Textures/
           T_Kestrel_BaseColor.jpg          2048  sRGB
           T_Kestrel_Normal.png             2048  tangent-space normal (OpenGL +Y)
           T_Kestrel_MetallicSmoothness.png 2048  Unity Standard packing:
                                                 R = metallic, G = occlusion (1),
                                                 B = 0, A = smoothness (1 - roughness)

The glTF metallicRoughness map stores roughness in G and metallic in B; Unity
Standard expects metallic in R and smoothness in A.  The source map has no AO
(R is constant 1), so the Unity map's G occlusion channel is filled with white.
The prototype normal map already uses the OpenGL (+Y) convention Unity wants.

Run:  python game/ArtSource/scripts/kestrel_textures.py
"""
from __future__ import annotations

import io
import json
import os
import struct
import sys

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
GAME_ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
REPO_ROOT = os.path.abspath(os.path.join(GAME_ROOT, ".."))
DEFAULT_INPUT = os.path.join(REPO_ROOT, "..", "Prototype Images for Chaos Doom", "Heroes", "Kestrel.glb")
OUT_DIR = os.path.join(GAME_ROOT, "Assets", "_Project", "Art", "Characters", "Kestrel", "Textures")
SIZE = 2048


def read_glb_images(path: str):
    with open(path, "rb") as f:
        data = f.read()
    magic, version, total = struct.unpack_from("<4sII", data, 0)
    if magic != b"glTF" or version != 2:
        raise SystemExit("Not a glTF 2.0 binary: " + path)
    offset = 12
    doc = None
    blob = None
    while offset < total:
        length, ctype = struct.unpack_from("<II", data, offset)
        chunk = data[offset + 8: offset + 8 + length]
        offset += 8 + length
        if ctype == 0x4E4F534A:
            doc = json.loads(chunk.decode("utf-8"))
        elif ctype == 0x004E4942:
            blob = chunk
    if doc is None or blob is None:
        raise SystemExit("GLB is missing JSON or BIN chunk")
    images = []
    for image in doc.get("images", []):
        view = doc["bufferViews"][image["bufferView"]]
        start = view.get("byteOffset", 0)
        raw = blob[start: start + view["byteLength"]]
        images.append((image.get("name", "image"), image.get("mimeType", "image/png"), raw))
    return images


def classify(name: str, index: int) -> str:
    low = name.lower()
    if "normal" in low:
        return "normal"
    if "metallic" in low or "roughness" in low:
        return "mr"
    return "base"


def main():
    input_path = sys.argv[1] if len(sys.argv) > 1 else DEFAULT_INPUT
    if not os.path.exists(input_path):
        raise SystemExit("Missing prototype Kestrel GLB: " + input_path)
    os.makedirs(OUT_DIR, exist_ok=True)

    found = {}
    for index, (name, mime, raw) in enumerate(read_glb_images(input_path)):
        tag = classify(name, index)
        if tag in found:
            continue
        im = Image.open(io.BytesIO(raw))
        found[tag] = im
        print("KESTRELTEX source[%d] %s -> %s %s %s (%d bytes)" % (index, name, tag, im.size, im.mode, len(raw)))

    missing = [k for k in ("base", "mr", "normal") if k not in found]
    if missing:
        raise SystemExit("GLB is missing textures: " + ", ".join(missing))

    # Base colour: sRGB JPEG at 2048.
    base = found["base"].convert("RGB").resize((SIZE, SIZE), Image.LANCZOS)
    base_path = os.path.join(OUT_DIR, "T_Kestrel_BaseColor.jpg")
    base.save(base_path, quality=91, subsampling=0, optimize=True)

    # Normal map: keep as PNG at 2048.
    normal = found["normal"].convert("RGB").resize((SIZE, SIZE), Image.LANCZOS)
    normal_path = os.path.join(OUT_DIR, "T_Kestrel_Normal.png")
    normal.save(normal_path, optimize=True)

    # Unity Standard metallic/smoothness packing.
    mr = np.asarray(found["mr"].convert("RGB")).astype(np.float32) / 255.0
    packed = np.empty((mr.shape[0], mr.shape[1], 4), dtype=np.float32)
    packed[..., 0] = mr[..., 2]          # metallic (glTF B)
    packed[..., 1] = 1.0                 # occlusion (none baked)
    packed[..., 2] = 0.0
    packed[..., 3] = 1.0 - mr[..., 1]    # smoothness = 1 - roughness (glTF G)
    packed_img = Image.fromarray(np.clip(packed * 255.0 + 0.5, 0, 255).astype(np.uint8), "RGBA")
    packed_img = packed_img.resize((SIZE, SIZE), Image.LANCZOS)
    mask_path = os.path.join(OUT_DIR, "T_Kestrel_MetallicSmoothness.png")
    packed_img.save(mask_path, optimize=True)

    for path in (base_path, normal_path, mask_path):
        print("KESTRELTEX wrote %s (%d bytes)" % (path, os.path.getsize(path)))


if __name__ == "__main__":
    main()
