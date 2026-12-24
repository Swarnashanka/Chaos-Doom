"""Bake the prototype VK-7 Chatter and Lobber PBR maps for Unity Standard.

Sources : <Prototype folder>/Weapons/VK-7 Chatter.glb   (three packed 4K PNGs)
          <Prototype folder>/Weapons/Lobber.glb         (three packed 4K PNGs)
Outputs : game/Assets/_Project/Art/Weapons/<Name>/Textures/
            T_<Name>_BaseColor.jpg          2048  sRGB
            T_<Name>_Normal.png             2048  tangent-space normal (OpenGL +Y)
            T_<Name>_MetallicSmoothness.png 2048  Unity Standard packing:
                                                 R = metallic (glTF B),
                                                 G = occlusion (1, none baked),
                                                 B = 0,
                                                 A = smoothness (1 - roughness, glTF G)

Run:  python game/ArtSource/scripts/weapon_textures.py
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
PROTO_DIR = os.path.join(REPO_ROOT, "..", "Prototype Images for Chaos Doom", "Weapons")
ART_WEAPONS = os.path.join(GAME_ROOT, "Assets", "_Project", "Art", "Weapons")
SIZE = 2048

# folder name, texture prefix, prototype file
WEAPONS = (
    ("VK7_Chatter", "T_VK7", "VK-7 Chatter.glb"),
    ("Lobber", "T_Lobber", "Lobber.glb"),
)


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


def classify(name: str) -> str:
    low = name.lower()
    if "normal" in low:
        return "normal"
    if "metallic" in low or "roughness" in low:
        return "mr"
    return "base"


def bake_one(folder: str, prefix: str, glb_name: str) -> None:
    input_path = os.path.join(PROTO_DIR, glb_name)
    if not os.path.exists(input_path):
        raise SystemExit("Missing prototype weapon GLB: " + input_path)
    out_dir = os.path.join(ART_WEAPONS, folder, "Textures")
    os.makedirs(out_dir, exist_ok=True)

    found = {}
    for index, (name, mime, raw) in enumerate(read_glb_images(input_path)):
        tag = classify(name)
        if tag in found:
            continue
        im = Image.open(io.BytesIO(raw))
        found[tag] = im
        print("WEAPONTEX source[%d] %s -> %s %s %s (%d bytes)" % (index, name, tag, im.size, im.mode, len(raw)))

    missing = [k for k in ("base", "mr", "normal") if k not in found]
    if missing:
        raise SystemExit(glb_name + " is missing textures: " + ", ".join(missing))

    base = found["base"].convert("RGB").resize((SIZE, SIZE), Image.LANCZOS)
    base_path = os.path.join(out_dir, prefix + "_BaseColor.jpg")
    base.save(base_path, quality=91, subsampling=0, optimize=True)

    normal = found["normal"].convert("RGB").resize((SIZE, SIZE), Image.LANCZOS)
    normal_path = os.path.join(out_dir, prefix + "_Normal.png")
    normal.save(normal_path, optimize=True)

    mr = np.asarray(found["mr"].convert("RGB")).astype(np.float32) / 255.0
    packed = np.empty((mr.shape[0], mr.shape[1], 4), dtype=np.float32)
    packed[..., 0] = mr[..., 2]          # metallic (glTF B)
    packed[..., 1] = 1.0                 # occlusion (none baked)
    packed[..., 2] = 0.0
    packed[..., 3] = 1.0 - mr[..., 1]    # smoothness = 1 - roughness (glTF G)
    packed_img = Image.fromarray(np.clip(packed * 255.0 + 0.5, 0, 255).astype(np.uint8), "RGBA")
    packed_img = packed_img.resize((SIZE, SIZE), Image.LANCZOS)
    mask_path = os.path.join(out_dir, prefix + "_MetallicSmoothness.png")
    packed_img.save(mask_path, optimize=True)

    for path in (base_path, normal_path, mask_path):
        print("WEAPONTEX wrote %s (%d bytes)" % (path, os.path.getsize(path)))


def main() -> None:
    for folder, prefix, glb_name in WEAPONS:
        bake_one(folder, prefix, glb_name)


if __name__ == "__main__":
    main()
