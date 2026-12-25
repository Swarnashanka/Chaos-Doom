"""Bake the 12 prototype primary weapon PBR maps for Unity Standard.

Sources : <Prototype folder>/Weapons/*.glb   (three packed 4K PNGs each)
Outputs : game/Assets/_Project/Art/Weapons/<Name>/Textures/
            T_<Name>_BaseColor.jpg          8-bit  sRGB
            T_<Name>_Normal.png             tangent-space normal (OpenGL +Y)
            T_<Name>_MetallicSmoothness.png Unity Standard packing:
                                                 R = metallic (glTF B),
                                                 G = occlusion (1, none baked),
                                                 B = 0,
                                                 A = smoothness (1 - roughness, glTF G)

VK-7 Chatter and Lobber bake at 1024 px; the ten remaining primaries bake at
512 px so the full 12-weapon roster stays inside the mobile texture budget and
the GitHub Pages WebGL data archive stays under its 100 MB per-file limit.
The Unity pipeline sets each importer's maxTextureSize to match.

Run:  python game/ArtSource/scripts/weapon_textures.py [name-filter ...]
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

# folder name, texture prefix, prototype file, baked size
WEAPONS = (
    ("VK7_Chatter", "T_VK7", "VK-7 Chatter.glb", 1024),
    ("Lobber", "T_Lobber", "Lobber.glb", 1024),
    ("Pocket_Storm", "T_PocketStorm", "Pocket Storm.glb", 512),
    ("Double_Trouble", "T_DoubleTrouble", "Double Trouble.glb", 512),
    ("Longlook", "T_Longlook", "Longlook.glb", 512),
    ("Naildriver", "T_Naildriver", "NailDriver.glb", 512),
    ("Whisper", "T_Whisper", "Whisper.glb", 512),
    ("Pulsebow", "T_Pulsebow", "Pulsebow.glb", 512),
    ("Ricochet", "T_Ricochet", "Ricochet.glb", 512),
    ("Needler", "T_Needler", "Needler.glb", 512),
    ("Arc_Coil", "T_ArcCoil", "Arc Coil.glb", 512),
    ("Boomtube", "T_Boomtube", "Boomtube.glb", 512),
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


def bake_one(folder: str, prefix: str, glb_name: str, size: int) -> None:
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

    base = found["base"].convert("RGB").resize((size, size), Image.LANCZOS)
    base_path = os.path.join(out_dir, prefix + "_BaseColor.jpg")
    base.save(base_path, quality=91, subsampling=0, optimize=True)

    normal = found["normal"].convert("RGB").resize((size, size), Image.LANCZOS)
    normal_path = os.path.join(out_dir, prefix + "_Normal.png")
    normal.save(normal_path, optimize=True)

    mr = np.asarray(found["mr"].convert("RGB")).astype(np.float32) / 255.0
    packed = np.empty((mr.shape[0], mr.shape[1], 4), dtype=np.float32)
    packed[..., 0] = mr[..., 2]          # metallic (glTF B)
    packed[..., 1] = 1.0                 # occlusion (none baked)
    packed[..., 2] = 0.0
    packed[..., 3] = 1.0 - mr[..., 1]    # smoothness = 1 - roughness (glTF G)
    packed_img = Image.fromarray(np.clip(packed * 255.0 + 0.5, 0, 255).astype(np.uint8), "RGBA")
    packed_img = packed_img.resize((size, size), Image.LANCZOS)
    mask_path = os.path.join(out_dir, prefix + "_MetallicSmoothness.png")
    packed_img.save(mask_path, optimize=True)

    for path in (base_path, normal_path, mask_path):
        print("WEAPONTEX wrote %s %dpx (%d bytes)" % (path, size, os.path.getsize(path)))


def main() -> None:
    filters = [a.lower() for a in sys.argv[1:]]
    for folder, prefix, glb_name, size in WEAPONS:
        if filters and not any(f in folder.lower() or f in glb_name.lower() for f in filters):
            continue
        bake_one(folder, prefix, glb_name, size)


if __name__ == "__main__":
    main()
