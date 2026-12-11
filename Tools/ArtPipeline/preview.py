#!/usr/bin/env python3
"""Review sheets for exported art.

    python Tools/ArtPipeline/preview.py hero_ash_knight           # rig: rest pose + stress poses
    python Tools/ArtPipeline/preview.py --sheet heroes,enemies    # contact sheet of categories
    python Tools/ArtPipeline/preview.py --sheet all --out Docs/contact_sheet.png

Rig previews re-assemble the exported parts from <id>.rig.json exactly as the game does
(each part rotates around its pivot, children follow their parents) and show:
  rest pose at 1x, stress poses (limbs rotated to their animation extremes) to reveal gaps at
  joints, and the character at real gameplay size on light and dark ground. Output goes to
  Tools/ArtPipeline/.cache/preview_<id>.png unless --out is given.
"""
import argparse
import json
import math
import os
import sys

from PIL import Image, ImageDraw

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
GEN = os.path.join(ROOT, "Assets", "Game", "Art", "Generated")
CACHE = os.path.join(ROOT, "Tools", "ArtPipeline", ".cache")
DARK = (43, 35, 29, 255)
LIGHT = (142, 115, 86, 255)
GROUND = (86, 65, 47, 255)

STRESS_POSES = {
    "walk-contact": {"leg-front": 24, "leg-back": -24, "arm-front": -16, "arm-back": 16},
    "walk-contact-2": {"leg-front": -24, "leg-back": 24, "arm-front": 16, "arm-back": -16},
    "attack-windup": {"arm-front": 70, "torso": -6, "arm-back": -20},
    "attack-follow": {"arm-front": -80, "torso": 8, "head": 4},
    "hit": {"torso": -8, "head": -6, "arm-front": 20, "arm-back": 20},
}


def find_rig(asset_id):
    for cat in os.listdir(GEN):
        p = os.path.join(GEN, cat, f"{asset_id}.rig.json")
        if os.path.exists(p):
            return p
    return None


def compose(rig_path, angles=None, scale=1.0):
    """Assemble a rig into one RGBA image on the source canvas (y down)."""
    angles = angles or {}
    with open(rig_path, encoding="utf-8") as f:
        rig = json.load(f)
    folder = os.path.dirname(rig_path)
    cw, ch = rig["canvas"]
    parts = {p["name"]: p for p in rig["parts"]}

    def world_transform(name):
        # Returns (pivot position in canvas px, total rotation degrees) after parent rotations.
        p = parts[name]
        px, py = p["pivotCanvas"]
        parent = p.get("parent", "root")
        if parent == "root" or parent not in parts:
            return (px, py), angles.get(name, 0.0)
        (ppx, ppy), prot = world_transform(parent)
        rpx, rpy = parts[parent]["pivotCanvas"]
        dx, dy = px - rpx, py - rpy
        r = math.radians(prot)
        # canvas y points down, so a positive (counter-clockwise on screen) rotation uses -r here
        nx = ppx + dx * math.cos(r) + dy * math.sin(r)
        ny = ppy - dx * math.sin(r) + dy * math.cos(r)
        return (nx, ny), prot + angles.get(name, 0.0)

    canvas = Image.new("RGBA", (int(cw * scale), int(ch * scale)), (0, 0, 0, 0))
    for p in sorted(rig["parts"], key=lambda q: q["z"]):
        img = Image.open(os.path.join(folder, p["sprite"])).convert("RGBA")
        (wx, wy), rot = world_transform(p["name"])
        pw, ph = img.size
        pivot_px = (p["pivot"][0] * pw, (1 - p["pivot"][1]) * ph)
        # rotate around the pivot: expand onto a canvas centred on the pivot
        big = max(pw, ph) * 2 + 4
        holder = Image.new("RGBA", (big, big), (0, 0, 0, 0))
        holder.paste(img, (int(big / 2 - pivot_px[0]), int(big / 2 - pivot_px[1])))
        holder = holder.rotate(rot, resample=Image.BICUBIC, center=(big / 2, big / 2))
        if scale != 1.0:
            holder = holder.resize((max(1, int(big * scale)), max(1, int(big * scale))), Image.LANCZOS)
        canvas.alpha_composite(holder, (int(wx * scale - holder.width / 2), int(wy * scale - holder.height / 2)))
    return canvas, rig


def on_bg(img, color):
    bg = Image.new("RGBA", img.size, color)
    bg.alpha_composite(img)
    return bg


def rig_preview(asset_id, out):
    rig_path = find_rig(asset_id)
    if not rig_path:
        print(f"No exported rig for {asset_id}; run export_art.py first.")
        return 1
    rest, rig = compose(rig_path)
    cw, ch = rig["canvas"]
    tiles = [("rest", rest)]
    for name, angles in STRESS_POSES.items():
        tiles.append((name, compose(rig_path, angles)[0]))
    # gameplay size: about 77 px per unit at 1080p with the default camera
    game_scale = 77.0 / rig["ppu"]
    small = rest.resize((max(1, int(cw * game_scale)), max(1, int(ch * game_scale))), Image.LANCZOS)

    pad = 12
    sheet_w = (int(cw) + pad) * len(tiles) + pad
    sheet_h = int(ch) * 2 + pad * 4 + small.height
    sheet = Image.new("RGBA", (sheet_w, sheet_h), (24, 20, 17, 255))
    draw = ImageDraw.Draw(sheet)
    for i, (label, img) in enumerate(tiles):
        x = pad + i * (int(cw) + pad)
        sheet.alpha_composite(on_bg(img, LIGHT), (x, pad))
        sheet.alpha_composite(on_bg(img, DARK), (x, pad * 2 + int(ch)))
        ax, ay = rig["anchor"]
        draw.ellipse((x + ax - 2, pad + ay - 2, x + ax + 2, pad + ay + 2), outline=(255, 60, 60, 255))
        draw.text((x + 4, pad + 2), label, fill=(255, 255, 255, 255))
    y = pad * 3 + int(ch) * 2
    strip = Image.new("RGBA", (small.width * 4 + pad * 5, small.height), GROUND)
    for i in range(4):
        strip.alpha_composite(small, (pad + i * (small.width + pad), 0))
    # silhouette test: the same pose filled with solid ink, at gameplay size (ART_BIBLE section 6)
    sil = Image.new("RGBA", small.size, (30, 24, 19, 255))
    sil.putalpha(small.getchannel("A"))
    sil_tile = Image.new("RGBA", (small.width + pad * 2, small.height), (196, 182, 150, 255))
    sil_tile.alpha_composite(sil, (pad, 0))
    sheet.alpha_composite(strip, (pad, y))
    sheet.alpha_composite(sil_tile, (pad * 2 + strip.width, y))
    draw.text((pad * 3 + strip.width + sil_tile.width, y + 4), f"gameplay size ({game_scale:.2f}x) + silhouette", fill=(255, 255, 255, 255))
    os.makedirs(os.path.dirname(out), exist_ok=True)
    sheet.convert("RGB").save(out)
    print(f"Wrote {out}")
    return 0


def contact_sheet(categories, out):
    items = []
    for cat in sorted(os.listdir(GEN)):
        if categories != ["all"] and cat not in categories:
            continue
        folder = os.path.join(GEN, cat)
        for name in sorted(os.listdir(folder)):
            if name.endswith(".rig.json"):
                img, _ = compose(os.path.join(folder, name))
                items.append((name[:-9], img))
            elif name.endswith(".png") and "__" not in name:
                items.append((name[:-4], Image.open(os.path.join(folder, name)).convert("RGBA")))
    if not items:
        print("Nothing exported yet.")
        return 1
    cell = 200
    cols = 8
    rows = (len(items) + cols - 1) // cols
    sheet = Image.new("RGBA", (cols * cell, rows * (cell + 18)), (36, 30, 25, 255))
    draw = ImageDraw.Draw(sheet)
    for i, (label, img) in enumerate(items):
        k = min((cell - 16) / img.width, (cell - 16) / img.height, 1.0)
        thumb = img.resize((max(1, int(img.width * k)), max(1, int(img.height * k))), Image.LANCZOS)
        x, y = (i % cols) * cell, (i // cols) * (cell + 18)
        sheet.alpha_composite(on_bg(Image.new("RGBA", (cell - 8, cell - 8), (0, 0, 0, 0)), GROUND), (x + 4, y + 4))
        sheet.alpha_composite(thumb, (x + (cell - thumb.width) // 2, y + (cell - thumb.height) // 2))
        draw.text((x + 6, y + cell + 2), label[:30], fill=(238, 228, 204, 255))
    os.makedirs(os.path.dirname(out), exist_ok=True)
    sheet.convert("RGB").save(out)
    print(f"Wrote {out} ({len(items)} assets)")
    return 0


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("asset", nargs="?")
    ap.add_argument("--sheet", help="comma separated categories, or 'all'")
    ap.add_argument("--out")
    args = ap.parse_args()
    if args.sheet:
        cats = [c.strip() for c in args.sheet.split(",")]
        return contact_sheet(cats, args.out or os.path.join(CACHE, "contact_sheet.png"))
    if not args.asset:
        ap.print_help()
        return 1
    return rig_preview(args.asset, args.out or os.path.join(CACHE, f"preview_{args.asset}.png"))


if __name__ == "__main__":
    sys.exit(main())
