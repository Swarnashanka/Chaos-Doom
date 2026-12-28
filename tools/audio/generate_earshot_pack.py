"""Regenerates Chaos Doom's imported sound bank with Earshot.

Every clip is rendered locally by the Earshot CLI (deterministic DSP over a
CC0/public-domain learned catalogue plus physical synthesis). Earshot code is
MIT; rendered sounds are free for any use, commercial included, no credit
required. The original synth for the flash-bang ear ring stays in
ProceduralSfx.cs because Earshot has no tinnitus design.

Usage:
    python tools/audio/generate_earshot_pack.py

Requirements: `earshot` (pip install / local source), `numpy`, `soundfile`,
`soxr`. ffmpeg is not needed because this script only asks Earshot for WAV and
converts to 44.1 kHz PCM16 WAV for Unity with soundfile + soxr.

The script writes:
    game/Assets/_Project/Resources/Audio/*.wav   (one-shots, imported by Unity)
    game/Assets/_Project/Resources/Audio/*.ogg   (loops, imported by Unity)
    tools/audio/earshot-pack.log                 (commands + chosen designs)
"""

from __future__ import annotations

import os
import re
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

import numpy as np
import soundfile as sf
import soxr

REPO_ROOT = Path(__file__).resolve().parents[2]
OUT_DIR = REPO_ROOT / "game" / "Assets" / "_Project" / "Resources" / "Audio"
LOG_PATH = Path(__file__).resolve().parent / "earshot-pack.log"
SAMPLE_RATE = 44100

# (asset name, earshot args, whether the clip is a seamless loop)
# args starting with a quoted phrase are prompts; --sound selects a design.
PACK: list[tuple[str, list[str], bool]] = [
    # Combat one-shots
    ("sfx_explosion", ['"a big grenade explosion"', "--mono"], False),
    ("sfx_flashbang", ['"a sharp stun grenade bang, 0.8 seconds"', "--mono"], False),
    ("sfx_throw", ["--sound", "whoosh/fast", "--mono"], False),
    ("sfx_melee_swing", ["--sound", "whoosh/blade", "--mono"], False),
    ("sfx_melee_heavy", ["--sound", "hit/crit", "--mono"], False),
    ("sfx_air_slam", ["--sound", "slam/title", "--mono"], False),
    ("sfx_pickup", ['"a bright pickup chime"', "--mono"], False),
    ("sfx_hit", ['"a short metallic hitmarker tick, 0.15 seconds"', "--mono"], False),
    ("sfx_weapon_rifle", ['"a punchy assault rifle shot"', "--mono"], False),
    ("sfx_weapon_shotgun", ['"a heavy shotgun blast"', "--mono"], False),
    ("sfx_weapon_sniper", ['"a powerful sniper rifle shot"', "--mono"], False),
    ("sfx_weapon_energy", ['"a sci-fi plasma rifle shot"', "--mono"], False),
    ("sfx_weapon_launcher", ['"a thumping grenade launcher shot"', "--mono"], False),
    ("sfx_reload", ["--sound", "gun/reload", "--mono"], False),
    ("sfx_swap", ['"a quick weapon holster click"', "--mono"], False),
    ("sfx_jump", ["--sound", "jump/soft", "--mono"], False),
    ("sfx_land", ["--sound", "land/concrete", "--mono"], False),
    ("sfx_step_1", ['"a single boot footstep on metal deck"', "--mono"], False),
    ("sfx_step_2", ['"a single boot footstep on metal deck"', "--seed", "2", "--mono"], False),
    ("sfx_ability", ['"a short energy shield burst, 0.7 seconds"', "--mono"], False),
    ("sfx_victory", ['"a victory fanfare, 2 seconds"', "--mono"], False),
    ("sfx_defeat", ["--sound", "lose/descend", "--dur", "1.2", "--mono"], False),
    # Menu / pause / result UI
    ("ui_hover", ["--sound", "hover/tone", "--mono"], False),
    ("ui_click", ["--sound", "menu/select", "--dur", "0.42", "--mono"], False),
    ("ui_back", ["--sound", "menu/back", "--dur", "0.30", "--mono"], False),
    ("ui_toggle", ["--sound", "toggle/up", "--dur", "0.25", "--mono"], False),
    ("ui_open", ["--sound", "open/lift", "--dur", "0.55", "--mono"], False),
    ("ui_success", ["--sound", "success/rise", "--dur", "0.70", "--mono"], False),
    ("ui_error", ["--sound", "buzzer/deny", "--mono"], False),
    # Loops
    ("sfx_jetpack_loop", ["--sound", "fire/large", "--mono"], True),
    ("amb_arena", ["--sound", "factory/workshop"], True),
    ("music_menu", ["--sound", "bed/warm"], True),
]

FIRST_LINE = re.compile(r"^(?P<file>[^:]+): (?P<design>\S+) \((?P<detail>.*)\)")


def split_args(args: list[str]) -> list[str]:
    """Turn a tiny shell-like arg list into real argv without invoking a shell."""
    out: list[str] = []
    for arg in args:
        arg = arg.strip()
        if len(arg) >= 2 and arg[0] == '"' and arg[-1] == '"':
            out.append(arg[1:-1])
        else:
            out.append(arg)
    return out


def render(name: str, args: list[str], raw_dir: Path) -> tuple[Path, str]:
    raw = raw_dir / f"{name}.wav"
    argv = [
        sys.executable,
        "-m",
        "earshot",
        "make",
        *split_args(args),
        "-o",
        str(raw),
    ]
    result = subprocess.run(argv, capture_output=True, text=True)
    output = (result.stdout + result.stderr).strip()
    first = output.splitlines()[0] if output else ""
    if result.returncode != 0 or not raw.exists():
        raise RuntimeError(f"earshot failed for {name}: {output}")
    return raw, first


def convert(name: str, raw: Path, is_loop: bool) -> Path:
    data, sr = sf.read(raw, always_2d=True)
    # Every one-shot is mono; the ambience bed and menu music stay stereo.
    mono = not name.startswith(("amb_", "music_"))
    if mono:
        data = data.mean(axis=1, keepdims=True)

    if sr != SAMPLE_RATE:
        data = soxr.resample(data, sr, SAMPLE_RATE, quality="HQ")

    if not is_loop:
        # Trim inaudible trailing silence, keep a short tail, and fade the last
        # 15 ms to zero so the clip can never click when it ends.
        envelope = np.abs(data).max(axis=1)
        audible = np.flatnonzero(envelope > 0.0015)
        if audible.size:
            end = min(len(data), int(audible[-1]) + int(0.06 * SAMPLE_RATE))
            data = data[:end].copy()
        fade = min(len(data), int(0.015 * SAMPLE_RATE))
        if fade > 0:
            ramp = np.linspace(1.0, 0.0, fade, dtype=np.float32) ** 2
            data[-fade:] *= ramp[:, None]

    # Guard against inter-sample overs and clamp to PCM16-safe range.
    peak = float(np.abs(data).max()) if data.size else 0.0
    if peak > 0.97:
        data = data * (0.97 / peak)

    OUT_DIR.mkdir(parents=True, exist_ok=True)
    # Long seamless loops are stored as Ogg Vorbis to keep the repo and the
    # WebGL payload small; short one-shots stay PCM16 WAV as clean sources
    # (Unity's AudioImportSettings re-compresses each clip on import).
    if is_loop:
        out = OUT_DIR / f"{name}.ogg"
        stale = OUT_DIR / f"{name}.wav"
        if stale.exists():
            stale.unlink()
        # libsndfile 1.2.2 can crash writing a long OGG in one huge call on
        # Windows, so feed the Vorbis encoder in small blocks.
        with sf.SoundFile(out, "w", samplerate=SAMPLE_RATE, channels=data.shape[1],
                          format="OGG", subtype="VORBIS") as handle:
            for offset in range(0, data.shape[0], 4096):
                handle.write(data[offset:offset + 4096])
    else:
        out = OUT_DIR / f"{name}.wav"
        sf.write(out, data.astype(np.float32), SAMPLE_RATE, subtype="PCM_16")
    return out


def main() -> int:
    raw_dir = Path(tempfile.mkdtemp(prefix="earshot-pack-"))
    log_lines: list[str] = []
    total_bytes = 0
    try:
        for name, args, is_loop in PACK:
            raw, first = render(name, args, raw_dir)
            out = convert(name, raw, is_loop)
            info = sf.info(out)
            total_bytes += out.stat().st_size
            line = (
                f"{out.name}  {info.duration:5.2f}s  {info.channels}ch  "
                f"{info.samplerate}Hz  {info.format}/{info.subtype}  <- {first}"
            )
            print(line)
            log_lines.append(line)
            log_lines.append("  earshot make " + " ".join(args) + f" -o {name}.wav")
    finally:
        shutil.rmtree(raw_dir, ignore_errors=True)

    LOG_PATH.write_text("\n".join(log_lines) + "\n", encoding="utf-8")
    print(f"\nWrote {len(PACK)} clips ({total_bytes / (1024 * 1024):.2f} MB) to {OUT_DIR}")
    print(f"Log: {LOG_PATH}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
