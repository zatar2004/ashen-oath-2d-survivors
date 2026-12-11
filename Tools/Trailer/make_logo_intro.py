#!/usr/bin/env python3
"""Renders the Ashen Oath logo intro (6.5 s, 1920x1080, 60 fps) in the style of a studio/game
logo sting: dark bokeh background, emblem drops in, title scales in, a light sweep and ring
pulse and the divider draws out.

    python Tools/Trailer/make_logo_intro.py
Output: Assets/StreamingAssets/ashen-oath-intro.mp4 (and a copy in Docs/Marketing/Logo).
Inputs: Docs/Marketing/Logo/logo_emblem.png, logo_title.png, logo_divider.png (1200x700).
"""
import math
import os
import subprocess
import wave

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
LOGO = os.path.join(ROOT, "Docs", "Marketing", "Logo")
OUT = os.path.join(ROOT, "Assets", "StreamingAssets", "ashen-oath-intro.mp4")
FONT = os.path.join(ROOT, "Assets", "Game", "Fonts", "BodoniModa.ttf")
W, H, FPS, DUR = 1920, 1080, 60, 6.5
TMP = os.path.join(ROOT, "Tools", "Trailer", ".cache", "logo_frames")


def ease_out_back(t, s=1.6):
    t -= 1
    return t * t * ((s + 1) * t + s) + 1


def ease_out(t):
    return 1 - (1 - t) ** 3


def clamp(x):
    return max(0.0, min(1.0, x))


def bokeh(t):
    img = Image.new("RGB", (W, H), (14, 9, 18))
    d = ImageDraw.Draw(img)
    blobs = [((0.18, 0.25), (84, 52, 122)), ((0.80, 0.22), (40, 48, 96)), ((0.72, 0.78), (110, 40, 70)),
             ((0.22, 0.80), (120, 84, 40)), ((0.50, 0.50), (60, 30, 80))]
    for i, ((x, y), c) in enumerate(blobs):
        ox = 0.03 * math.sin(t * 0.6 + i * 1.7)
        oy = 0.03 * math.cos(t * 0.5 + i)
        r = 330 + 40 * math.sin(t * 0.8 + i)
        cx, cy = (x + ox) * W, (y + oy) * H
        d.ellipse((cx - r, cy - r, cx + r, cy + r), fill=tuple(int(v * 0.55) for v in c))
    return img.filter(ImageFilter.GaussianBlur(160))


def place(canvas, layer, scale, alpha, dy=0):
    if alpha <= 0 or scale <= 0:
        return
    w, h = layer.size
    lw, lh = int(w * scale), int(h * scale)
    l = layer.resize((max(1, lw), max(1, lh)), Image.LANCZOS)
    if alpha < 1:
        a = l.getchannel("A").point(lambda v: int(v * alpha))
        l.putalpha(a)
    canvas.alpha_composite(l, ((W - lw) // 2, (H - lh) // 2 - 60 + int(dy)))


def main():
    os.makedirs(TMP, exist_ok=True)
    k = 1.25  # logo size on screen
    em = Image.open(os.path.join(LOGO, "logo_emblem.png")).convert("RGBA")
    ti = Image.open(os.path.join(LOGO, "logo_title.png")).convert("RGBA")
    dv = Image.open(os.path.join(LOGO, "logo_divider.png")).convert("RGBA")
    n = int(DUR * FPS)
    for f in range(n):
        t = f / FPS
        frame = bokeh(t).convert("RGBA")
        # ring pulse when the title lands
        if 1.1 < t < 2.3:
            p = (t - 1.1) / 1.2
            ring = Image.new("RGBA", (W, H), (0, 0, 0, 0))
            rd = ImageDraw.Draw(ring)
            r = 200 + 900 * ease_out(p)
            rd.ellipse((W / 2 - r, H / 2 - 60 - r, W / 2 + r, H / 2 - 60 + r), outline=(244, 213, 126, int(150 * (1 - p))), width=6)
            frame.alpha_composite(ring.filter(ImageFilter.GaussianBlur(2)))
        # emblem drops in, title scales in with overshoot, divider widens
        te = clamp((t - 0.35) / 0.6)
        place(frame, em, k, te, dy=-80 * (1 - ease_out(te)))
        tt = clamp((t - 0.75) / 0.55)
        place(frame, ti, k * (0.6 + 0.4 * ease_out_back(tt)) if tt > 0 else 0, clamp(tt * 2))
        td = clamp((t - 1.4) / 0.6)
        if td > 0:
            w, h = dv.size
            crop = dv.crop((int(w / 2 - w / 2 * ease_out(td)), 0, int(w / 2 + w / 2 * ease_out(td)), h))
            full = Image.new("RGBA", dv.size, (0, 0, 0, 0))
            full.alpha_composite(crop, (int(w / 2 - w / 2 * ease_out(td)), 0))
            place(frame, full, k, 1.0)
        # light sweep across the logo
        if 1.6 < t < 2.6:
            p = (t - 1.6) / 1.0
            sweep = Image.new("L", (W, H), 0)
            sd = ImageDraw.Draw(sweep)
            x = -400 + (W + 800) * p
            sd.polygon([(x, 0), (x + 160, 0), (x - 240, H), (x - 400, H)], fill=110)
            sweep = sweep.filter(ImageFilter.GaussianBlur(40))
            logo_mask = Image.new("L", (W, H), 0)
            tmp = Image.new("RGBA", (W, H), (0, 0, 0, 0))
            place(tmp, ti, k, 1.0)
            place(tmp, em, k, 1.0)
            m = np.minimum(np.asarray(sweep, dtype=np.uint16), np.asarray(tmp.getchannel("A"), dtype=np.uint16))
            glow = Image.new("RGBA", (W, H), (255, 246, 222, 0))
            glow.putalpha(Image.fromarray(m.astype(np.uint8)))
            frame.alpha_composite(glow)
        # gentle breathing of the whole lockup is implied by the bokeh; fade to black at the end
        out = frame.convert("RGB")
        fade = min(clamp(t / 0.3), clamp((DUR - t) / 0.6))
        if fade < 1:
            out = Image.blend(Image.new("RGB", (W, H), (0, 0, 0)), out, fade)
        out.save(os.path.join(TMP, f"f_{f:04d}.jpg"), quality=93)

    # sound: low boom on the emblem, whoosh into the title, shimmer on the sweep
    sr = 48000
    tt = np.arange(int(DUR * sr)) / sr
    a = np.zeros_like(tt)
    def env(t0, att, dec):
        x = tt - t0
        return np.where(x < 0, 0, np.where(x < att, x / att, np.exp(-(x - att) / dec)))
    rng = np.random.default_rng(3)
    noise = rng.standard_normal(len(tt))
    a += 0.6 * np.sin(2 * np.pi * (48 + 30 * np.exp(-(tt - 0.4).clip(0) * 4)) * tt) * env(0.4, 0.01, 0.9)
    whoosh = np.convolve(noise, np.ones(40) / 40, mode="same")
    a += 0.5 * whoosh * env(0.75, 0.35, 0.25)
    for fr in (880, 1320, 1760, 2640):
        a += 0.08 * np.sin(2 * np.pi * fr * tt) * env(1.6 + fr / 20000, 0.02, 0.9)
    a += 0.35 * np.sin(2 * np.pi * 73.4 * tt) * env(1.1, 0.02, 1.6)
    a *= np.minimum(1, (DUR - tt) / 0.6).clip(0)
    a = a / (np.abs(a).max() + 1e-9) * 0.8
    wav = os.path.join(TMP, "sting.wav")
    with wave.open(wav, "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(sr)
        w.writeframes((a * 32767).astype(np.int16).tobytes())

    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    subprocess.run(["ffmpeg", "-y", "-v", "error", "-framerate", str(FPS), "-i", os.path.join(TMP, "f_%04d.jpg"),
                    "-i", wav, "-c:v", "libx264", "-pix_fmt", "yuv420p", "-crf", "17", "-preset", "medium",
                    "-vf", "scale=in_range=pc:out_range=tv,format=yuv420p", "-color_primaries", "bt709", "-color_trc", "bt709", "-colorspace", "bt709", "-bf", "0", "-c:a", "aac", "-b:a", "160k", "-shortest", "-movflags", "+faststart", OUT], check=True)
    subprocess.run(["ffmpeg", "-y", "-v", "error", "-i", OUT, "-c", "copy", os.path.join(LOGO, "ashen-oath-intro.mp4")], check=True)
    print("Wrote", OUT)


if __name__ == "__main__":
    main()
