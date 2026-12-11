#!/usr/bin/env python3
"""Regenerates every Ashen Oath sound effect and music loop.

    python Tools/Audio/make_audio.py            # everything
    python Tools/Audio/make_audio.py --sfx      # only SFX
    python Tools/Audio/make_audio.py --music    # only music
    python Tools/Audio/make_audio.py --only gem_pickup,explosion

Output:
    Assets/Game/Audio/Sfx/<id>.wav or <id>_01.wav.. (44.1 kHz, 16-bit, mono)
    Assets/Game/Audio/Music/<id>.ogg  (44.1 kHz stereo Vorbis via ffmpeg; falls back to .wav
                                       if ffmpeg is missing or the decoded length is not exact)

Fully deterministic (fixed seeds), no downloads. After generating, it prints an analysis table
(peak/RMS, spectral balance, clipping, edge levels, loop-seam continuity) - a numeric proxy for
listening, since nothing here is judged by ear.
"""
import argparse
import os
import shutil
import subprocess
import sys
import tempfile
import zlib

import numpy as np
from scipy.io import wavfile

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

from dsp import SR, fade_edges, normalize, trim_tail, highpass  # noqa: E402
import sfx  # noqa: E402
import music  # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
SFX_DIR = os.path.join(ROOT, "Assets", "Game", "Audio", "Sfx")
MUSIC_DIR = os.path.join(ROOT, "Assets", "Game", "Audio", "Music")


def seed_for(name, variant):
    return (zlib.crc32(name.encode()) + 7919 * variant) & 0xFFFFFFFF


def to_int16(x):
    x = np.clip(x, -1.0, 1.0)
    return np.round(x * 32767.0).astype(np.int16)


def write_wav(path, x):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    wavfile.write(path, SR, to_int16(x))


# ----------------------------------------------------------------------------------------------
# analysis

def analyse(x):
    mono = x if x.ndim == 1 else x.mean(axis=1)
    peak = float(np.max(np.abs(x)))
    rms = float(np.sqrt(np.mean(mono ** 2)))
    spec = np.abs(np.fft.rfft(mono * np.hanning(len(mono)))) ** 2
    freqs = np.fft.rfftfreq(len(mono), 1 / SR)
    total = spec.sum() + 1e-20
    return {
        "dur": len(x) / SR,
        "peak_db": 20 * np.log10(peak + 1e-12),
        "rms_db": 20 * np.log10(rms + 1e-12),
        "crest_db": 20 * np.log10((peak + 1e-12) / (rms + 1e-12)),
        "centroid": float((spec * freqs).sum() / total),
        "lo": float(spec[freqs < 150].sum() / total),
        "hi": float(spec[freqs > 6000].sum() / total),
        "clipped": int(np.sum(np.abs(x) >= 0.999)),
        "nan": bool(np.isnan(x).any() or np.isinf(x).any()),
        "edge": float(max(np.max(np.abs(x[:1])), np.max(np.abs(x[-1:])))),
        "dc": float(np.mean(mono)),
    }


def _spec(seg):
    return np.abs(np.fft.rfft(seg.mean(axis=1) * np.hanning(len(seg))))


def seam_report(x, bar_samples):
    """Loop-seam continuity. Returns the jump across end->start, the 99.9th percentile of normal
    sample-to-sample steps, RMS just before the end / after the start, and the spectral flux
    across the seam divided by the median flux across the other bar lines (the seam is a bar line,
    so it should look like any other downbeat, ratio ~1)."""
    d = np.abs(np.diff(x, axis=0)).max(axis=1)
    jump = float(np.max(np.abs(x[0] - x[-1])))
    p999 = float(np.percentile(d, 99.9))
    w = int(0.05 * SR)
    rms_end = float(np.sqrt(np.mean(x[-w:] ** 2)))
    rms_start = float(np.sqrt(np.mean(x[:w] ** 2)))
    fl = 2048
    circ = np.concatenate([x[-fl:], x, x[:fl]])
    def flux_at(p):  # p: sample index in x of a bar line
        q = p + fl
        return float(np.sum((_spec(circ[q:q + fl]) - _spec(circ[q - fl:q])) ** 2))
    seam = flux_at(0)
    others = [flux_at(p) for p in range(bar_samples, len(x), bar_samples)]
    return jump, p999, rms_end, rms_start, seam / (np.median(others) + 1e-20)


def chroma_in_scale(x, scale):
    """Share of tonal energy (80 Hz - 2 kHz) that falls on pitch classes of the intended mode."""
    mono = x.mean(axis=1)
    fl = 8192
    acc = np.zeros(12)
    freqs = np.fft.rfftfreq(fl, 1 / SR)
    band = (freqs > 80) & (freqs < 2000)
    pcs = (np.round(12 * np.log2(freqs[band] / 440.0)) + 69).astype(int) % 12
    win = np.hanning(fl)
    for p in range(0, len(mono) - fl, fl // 2):
        sp = np.abs(np.fft.rfft(mono[p:p + fl] * win))[band] ** 2
        np.add.at(acc, pcs, sp)
    acc /= acc.sum()
    return float(sum(acc[pc] for pc in scale)), acc


# ----------------------------------------------------------------------------------------------
# generation

def clean_stale(directory, keep):
    if not os.path.isdir(directory):
        return
    for f in os.listdir(directory):
        base = f[:-5] if f.endswith(".meta") else f
        if base.lower().endswith((".wav", ".ogg")) and base not in keep:
            os.remove(os.path.join(directory, f))


def make_sfx(only=None):
    written = set()
    rows = []
    for name, (recipe, variants) in sfx.SFX.items():
        if only and name not in only:
            continue
        for v in range(variants):
            rng = np.random.default_rng(seed_for(name, v))
            x = np.asarray(recipe(rng, v), dtype=float)
            if x.ndim != 1:
                raise RuntimeError(f"{name}: SFX must be mono")
            x = highpass(x, 25, 2)   # remove DC / subsonic rumble before trimming and fades
            x = trim_tail(x, -66.0)
            x = fade_edges(x, fade_in=0.0015, fade_out=min(0.03, len(x) / SR * 0.2))
            x = normalize(x, sfx.PEAK_DB.get(name, sfx.DEFAULT_PEAK_DB))
            fname = f"{name}.wav" if variants == 1 else f"{name}_{v + 1:02d}.wav"
            write_wav(os.path.join(SFX_DIR, fname), x)
            written.add(fname)
            rows.append((fname, analyse(x)))
    if not only:
        clean_stale(SFX_DIR, written)
    return rows


def encode_ogg(wav_path, ogg_path, expected_frames):
    ff = shutil.which("ffmpeg")
    if not ff:
        return False, "ffmpeg not found"
    r = subprocess.run([ff, "-y", "-loglevel", "error", "-i", wav_path, "-c:a", "libvorbis", "-q:a", "6",
                        ogg_path], capture_output=True, text=True)
    if r.returncode != 0:
        return False, r.stderr.strip()
    # decode back and verify the exact sample count (loop accuracy)
    with tempfile.TemporaryDirectory() as td:
        back = os.path.join(td, "back.wav")
        r = subprocess.run([ff, "-y", "-loglevel", "error", "-i", ogg_path, "-c:a", "pcm_s16le", back],
                           capture_output=True, text=True)
        if r.returncode != 0:
            return False, r.stderr.strip()
        sr, data = wavfile.read(back)
    if sr != SR or len(data) != expected_frames:
        return False, f"decoded {len(data)} frames at {sr} Hz, expected {expected_frames}"
    return True, "ok"


def make_music(only=None):
    rows = []
    written = set()
    for name, fn in music.MUSIC.items():
        if only and name not in only:
            continue
        print(f"  rendering {name} ...", flush=True)
        x = fn()
        os.makedirs(MUSIC_DIR, exist_ok=True)
        with tempfile.TemporaryDirectory() as td:
            tmp_wav = os.path.join(td, name + ".wav")
            wavfile.write(tmp_wav, SR, to_int16(x))
            ogg = os.path.join(MUSIC_DIR, name + ".ogg")
            ok, msg = encode_ogg(tmp_wav, ogg, len(x))
            if ok:
                written.add(name + ".ogg")
                wav_out = os.path.join(MUSIC_DIR, name + ".wav")
                for p in (wav_out, wav_out + ".meta"):
                    if os.path.exists(p):
                        os.remove(p)
            else:
                print(f"  {name}: ogg unavailable ({msg}); writing wav", flush=True)
                if os.path.exists(ogg):
                    os.remove(ogg)
                shutil.copy(tmp_wav, os.path.join(MUSIC_DIR, name + ".wav"))
                written.add(name + ".wav")
        bpm, scale = music.INFO[name]
        bar = int(round(SR * 60 / bpm)) * 4
        rows.append((name, analyse(x), seam_report(x, bar), len(x), chroma_in_scale(x, scale)))
    if not only:
        clean_stale(MUSIC_DIR, written)
    return rows


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--sfx", action="store_true")
    ap.add_argument("--music", action="store_true")
    ap.add_argument("--only", default="")
    args = ap.parse_args()
    only = set(filter(None, args.only.split(","))) or None
    do_sfx = args.sfx or not args.music
    do_music = args.music or not args.sfx
    problems = []

    if do_sfx:
        print("SFX")
        rows = make_sfx(only)
        print(f"  {'file':28s} {'dur':>6s} {'peak':>6s} {'rms':>6s} {'crest':>5s} {'centr':>6s} "
              f"{'<150':>5s} {'>6k':>5s} clip edge")
        for fname, a in rows:
            print(f"  {fname:28s} {a['dur']:6.3f} {a['peak_db']:6.1f} {a['rms_db']:6.1f} {a['crest_db']:5.1f} "
                  f"{a['centroid']:6.0f} {a['lo']:5.2f} {a['hi']:5.2f} {a['clipped']:4d} {a['edge']:.4f}")
            if a["nan"] or a["clipped"] or a["peak_db"] > -0.9 or a["edge"] > 1e-3 or abs(a["dc"]) > 0.02:
                problems.append(f"{fname}: nan={a['nan']} clip={a['clipped']} peak={a['peak_db']:.1f} "
                                f"edge={a['edge']:.4f} dc={a['dc']:.3f}")
            if a["hi"] > 0.35:
                problems.append(f"{fname}: very bright ({a['hi']:.2f} of energy above 6 kHz)")
    if do_music:
        print("MUSIC")
        rows = make_music(only)
        names = ['C', 'C#', 'D', 'Eb', 'E', 'F', 'F#', 'G', 'G#', 'A', 'Bb', 'B']
        for name, a, (jump, p999, rms_end, rms_start, flux_ratio), frames, (in_scale, chroma) in rows:
            print(f"  {name:14s} {frames} frames = {a['dur']:.3f} s  peak {a['peak_db']:.1f} dBFS  rms {a['rms_db']:.1f}"
                  f"  centroid {a['centroid']:.0f} Hz  <150 {a['lo']:.2f}  >6k {a['hi']:.2f}  clip {a['clipped']}")
            print(f"  {'':14s} seam jump {jump:.5f} (99.9th pct step {p999:.5f})  rms end/start "
                  f"{rms_end:.4f}/{rms_start:.4f}  seam flux / median bar-line flux {flux_ratio:.2f}")
            top = np.argsort(chroma)[::-1][:7]
            print(f"  {'':14s} in-mode tonal energy {in_scale:.0%}; strongest pitch classes "
                  + " ".join(f"{names[i]}({chroma[i]:.0%})" for i in top))
            if a["nan"] or a["clipped"] or jump > max(p999, 1e-3):
                problems.append(f"{name}: nan={a['nan']} clip={a['clipped']} seam jump={jump:.5f}")
    if problems:
        print("PROBLEMS:")
        for p in problems:
            print("  " + p)
        sys.exit(1)
    print("make_audio: OK")


if __name__ == "__main__":
    main()
