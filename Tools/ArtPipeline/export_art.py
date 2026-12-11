#!/usr/bin/env python3
"""Export the editable SVG sources in ArtSource/ to runtime PNGs for Unity.

    python Tools/ArtPipeline/export_art.py                 # everything in the manifest
    python Tools/ArtPipeline/export_art.py --only hero_ash_knight,icon_ability_oathsteel_thrust
    python Tools/ArtPipeline/export_art.py --category heroes
    python Tools/ArtPipeline/export_art.py --check         # validate sources only, no export

Every asset is listed in Tools/ArtPipeline/asset_manifest.json. Two kinds exist:

* "sprite": the whole SVG canvas is rendered at export size. Pivot comes from the manifest,
  from data-anchor on the <svg> element, or defaults to the centre. 9-slice borders come from
  data-slice="left top right bottom" (canvas pixels).
* "rig": an articulated character. Each top-level <g id="part-NAME" data-pivot="x y"
  data-parent="P" data-z="N"> is rendered on its own, cropped to its visible pixels, and
  written with its joint pivot into <id>.rig.json (see ART_BIBLE.md section 7).

Rendering uses svg-render.mjs (headless Chrome/Edge). Post-processing dilates edge colour into
fully transparent pixels so bilinear filtering and mipmaps never show dark or white halos.
"""
import argparse
import json
import os
import re
import subprocess
import sys
import xml.etree.ElementTree as ET

import numpy as np
from PIL import Image

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
TOOLS = os.path.join(ROOT, "Tools", "ArtPipeline")
MANIFEST = os.path.join(TOOLS, "asset_manifest.json")
CACHE = os.path.join(TOOLS, ".cache")
OUT_ROOT = os.path.join(ROOT, "Assets", "Game", "Art", "Generated")
RENDERER = os.path.join(TOOLS, "svg-render.mjs")

SVG_NS = "http://www.w3.org/2000/svg"
XLINK_NS = "http://www.w3.org/1999/xlink"
ET.register_namespace("", SVG_NS)
ET.register_namespace("xlink", XLINK_NS)

FORBIDDEN_TAGS = {"filter", "image", "text", "foreignObject", "script", "style", "font", "use-external"}
PART_PREFIX = "part-"
CROP_PADDING = 4
DILATE_ITERATIONS = 24


def local(tag):
    return tag.split("}", 1)[1] if "}" in tag else tag


def parse_pair(text, what, asset_id):
    nums = [float(v) for v in re.split(r"[ ,]+", text.strip()) if v]
    if len(nums) != 2:
        raise ValueError(f"{asset_id}: {what} must be two numbers, got '{text}'")
    return nums


def validate_svg(asset, tree):
    """Returns (errors, warnings) for one source file."""
    errors, warnings = [], []
    root = tree.getroot()
    if local(root.tag) != "svg":
        errors.append("root element is not <svg>")
        return errors, warnings
    vb = root.get("viewBox")
    if not vb:
        errors.append("missing viewBox")
    else:
        parts = [float(v) for v in re.split(r"[ ,]+", vb.strip()) if v]
        w, h = root.get("width"), root.get("height")
        if len(parts) != 4 or parts[0] != 0 or parts[1] != 0:
            errors.append(f"viewBox must start at 0 0, got '{vb}'")
        elif w is None or h is None or float(w) != parts[2] or float(h) != parts[3]:
            errors.append(f"width/height ({w}x{h}) must equal the viewBox size ({parts[2]}x{parts[3]})")
    for el in root.iter():
        tag = local(el.tag)
        if tag in FORBIDDEN_TAGS:
            errors.append(f"forbidden element <{tag}>")
        for attr, value in el.attrib.items():
            name = local(attr)
            if name == "href" and value and not value.startswith("#"):
                errors.append(f"external reference '{value}'")
            if name == "filter":
                errors.append("filter attribute is not allowed")
            if name == "style" and ("url(" in value and "#" not in value):
                errors.append("style references an external url()")
    ids = [el.get("id") for el in root.iter() if el.get("id")]
    dupes = sorted({i for i in ids if ids.count(i) > 1})
    if dupes:
        errors.append(f"duplicate ids: {', '.join(dupes[:5])}")
    defs_ids = [el.get("id") for d in root.iter(f"{{{SVG_NS}}}defs") for el in d.iter() if el.get("id")]
    unprefixed = [i for i in defs_ids if not i.startswith(asset["id"])]
    if unprefixed:
        warnings.append(f"defs ids should be prefixed with the asset id: {', '.join(unprefixed[:5])}")
    if asset.get("kind") == "rig":
        parts = [g for g in root if local(g.tag) == "g" and (g.get("id") or "").startswith(PART_PREFIX)]
        if not parts:
            errors.append("rig source has no <g id=\"part-...\"> groups")
        names = {g.get("id")[len(PART_PREFIX):] for g in parts}
        for g in parts:
            pid = g.get("id")
            if not g.get("data-pivot"):
                errors.append(f"{pid} has no data-pivot")
            parent = g.get("data-parent", "root")
            if parent != "root" and parent not in names:
                errors.append(f"{pid} has unknown data-parent '{parent}'")
            if g.get("data-z") is None:
                errors.append(f"{pid} has no data-z")
        if not root.get("data-anchor"):
            errors.append("rig source has no data-anchor on <svg>")
    return errors, warnings


def canvas_size(root):
    return float(root.get("width")), float(root.get("height"))


def write_part_svg(tree, part_id, path):
    """Copy of the source keeping defs and the one part group (everything else removed)."""
    root = ET.fromstring(ET.tostring(tree.getroot()))
    for child in list(root):
        tag = local(child.tag)
        cid = child.get("id") or ""
        if tag == "defs":
            continue
        if tag == "g" and cid == part_id:
            continue
        root.remove(child)
    ET.ElementTree(root).write(path, encoding="utf-8", xml_declaration=True)


def write_full_svg(tree, path):
    """Copy of the source without the documentation-only shadow group."""
    root = ET.fromstring(ET.tostring(tree.getroot()))
    for child in list(root):
        if local(child.tag) == "g" and child.get("id") == "shadow" and child.get("data-export") != "true":
            root.remove(child)
    ET.ElementTree(root).write(path, encoding="utf-8", xml_declaration=True)


def dilate_edges(img):
    """Fill RGB of fully transparent pixels with the average colour of nearby visible pixels."""
    arr = np.asarray(img.convert("RGBA")).astype(np.float32)
    rgb, alpha = arr[..., :3], arr[..., 3]
    known = alpha > 0
    if known.all() or not known.any():
        return img
    rgb = np.where(known[..., None], rgb, 0.0)
    for _ in range(DILATE_ITERATIONS):
        if known.all():
            break
        acc = np.zeros_like(rgb)
        cnt = np.zeros(alpha.shape, dtype=np.float32)
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                if dx == 0 and dy == 0:
                    continue
                shifted_known = np.roll(np.roll(known, dy, axis=0), dx, axis=1)
                shifted_rgb = np.roll(np.roll(rgb, dy, axis=0), dx, axis=1)
                acc += shifted_rgb * shifted_known[..., None]
                cnt += shifted_known
        grow = (~known) & (cnt > 0)
        rgb[grow] = acc[grow] / cnt[grow][:, None]
        known = known | grow
    out = np.dstack([np.clip(rgb, 0, 255), alpha]).astype(np.uint8)
    return Image.fromarray(out, "RGBA")


def crop_to_content(img, padding):
    """Crop to visible pixels plus padding; returns (image, left, top) in source pixels."""
    alpha = np.asarray(img.convert("RGBA"))[..., 3]
    ys, xs = np.nonzero(alpha)
    if len(xs) == 0:
        return None, 0, 0
    left, right = xs.min() - padding, xs.max() + 1 + padding
    top, bottom = ys.min() - padding, ys.max() + 1 + padding
    canvas = Image.new("RGBA", (int(right - left), int(bottom - top)), (0, 0, 0, 0))
    src = img.convert("RGBA")
    canvas.paste(src.crop((max(0, left), max(0, top), min(src.width, right), min(src.height, bottom))),
                 (max(0, -left), max(0, -top)))
    return canvas, int(left), int(top)


def check_png(path):
    with open(path, "rb") as f:
        return f.read(8) == b"\x89PNG\r\n\x1a\n"


def run_renderer(jobs):
    if not jobs:
        return []
    os.makedirs(CACHE, exist_ok=True)
    jobs_path = os.path.join(CACHE, f"jobs_{os.getpid()}.json")  # unique: several exports may run at once
    with open(jobs_path, "w", encoding="utf-8") as f:
        json.dump(jobs, f)
    proc = subprocess.run(["node", RENDERER, jobs_path], capture_output=True, text=True)
    if proc.returncode not in (0, 2):
        raise RuntimeError(f"svg-render failed ({proc.returncode}): {proc.stderr[-2000:]}")
    return json.loads(proc.stdout)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--only", help="comma separated asset ids")
    ap.add_argument("--category", help="export one category")
    ap.add_argument("--check", action="store_true", help="validate sources without exporting")
    args = ap.parse_args()

    with open(MANIFEST, encoding="utf-8") as f:
        manifest = json.load(f)
    assets = manifest["assets"]
    if args.only:
        wanted = {s.strip() for s in args.only.split(",") if s.strip()}
        assets = [a for a in assets if a["id"] in wanted]
        missing = wanted - {a["id"] for a in assets}
        if missing:
            print(f"Not in manifest: {', '.join(sorted(missing))}")
            return 1
    if args.category:
        assets = [a for a in assets if a.get("category") == args.category]

    os.makedirs(CACHE, exist_ok=True)
    problems = 0
    jobs, plans = [], []
    for asset in assets:
        src = os.path.join(ROOT, asset["source"])
        if not os.path.exists(src):
            print(f"[MISSING] {asset['id']}: {asset['source']}")
            problems += 1
            continue
        try:
            tree = ET.parse(src)
        except ET.ParseError as e:
            print(f"[INVALID] {asset['id']}: {e}")
            problems += 1
            continue
        errors, warnings = validate_svg(asset, tree)
        for w in warnings:
            print(f"[warn] {asset['id']}: {w}")
        if errors:
            for e in errors:
                print(f"[ERROR] {asset['id']}: {e}")
            problems += 1
            continue
        if args.check:
            print(f"[ok] {asset['id']}")
            continue

        root = tree.getroot()
        cw, ch = canvas_size(root)
        scale = float(asset.get("export", {}).get("scale", 1))
        out_dir = os.path.join(OUT_ROOT, asset.get("category", "misc"))
        os.makedirs(out_dir, exist_ok=True)

        if asset.get("kind") == "rig":
            parts = [g for g in root if local(g.tag) == "g" and (g.get("id") or "").startswith(PART_PREFIX)]
            part_plans = []
            for g in parts:
                name = g.get("id")[len(PART_PREFIX):]
                tmp_svg = os.path.join(CACHE, f"{asset['id']}__{name}.svg")
                write_part_svg(tree, g.get("id"), tmp_svg)
                tmp_png = os.path.join(CACHE, f"{asset['id']}__{name}.png")
                jobs.append({"svg": tmp_svg, "out": tmp_png, "width": int(cw), "height": int(ch), "scale": scale})
                part_plans.append({"name": name, "g": g, "tmp_png": tmp_png})
            plans.append(("rig", asset, out_dir, root, part_plans, scale))
        else:
            tmp_svg = os.path.join(CACHE, f"{asset['id']}.svg")
            write_full_svg(tree, tmp_svg)
            ex = asset.get("export", {})
            w = int(ex.get("width", cw))
            h = int(ex.get("height", ch))
            out_png = os.path.join(out_dir, f"{asset['id']}.png")
            jobs.append({"svg": tmp_svg, "out": out_png, "width": w, "height": h, "scale": scale})
            plans.append(("sprite", asset, out_dir, root, out_png, (w, h, cw, ch, scale)))

    if args.check:
        print(f"Checked {len(assets)} assets, {problems} with errors.")
        return 1 if problems else 0

    results = {r["out"]: r for r in run_renderer(jobs)}
    for r in results.values():
        for w in r.get("warnings", []):
            print(f"[warn] {os.path.basename(r['svg'])}: {w}")
        if not r.get("ok"):
            print(f"[ERROR] render failed: {r['svg']}: {r.get('error')}")
            problems += 1

    for plan in plans:
        if plan[0] == "sprite":
            _, asset, out_dir, root, out_png, (w, h, cw, ch, scale) = plan
            if not results.get(out_png, {}).get("ok"):
                continue
            img = dilate_edges(Image.open(out_png))
            img.save(out_png, optimize=True)
            meta = {"asset": asset["id"], "ppu": asset.get("ppu", 128) * (w * scale / cw)}
            anchor = asset.get("pivot")
            if anchor is None and root.get("data-anchor"):
                ax, ay = parse_pair(root.get("data-anchor"), "data-anchor", asset["id"])
                anchor = [ax / cw, 1 - ay / ch]
            meta["pivot"] = anchor or [0.5, 0.5]
            if root.get("data-slice"):
                l, t, r_, b = [float(v) for v in re.split(r"[ ,]+", root.get("data-slice").strip())]
                k = w * scale / cw
                meta["border"] = [l * k, b * k, r_ * k, t * k]  # Unity order: left, bottom, right, top
            meta["size"] = [img.width, img.height]
            with open(os.path.join(out_dir, f"{asset['id']}.sprite.json"), "w", encoding="utf-8") as f:
                json.dump(meta, f, indent=2)
            ok = check_png(out_png)
            print(f"[{'exported' if ok else 'BAD-PNG'}] {asset['id']} -> {img.width}x{img.height}")
            problems += 0 if ok else 1
        else:
            _, asset, out_dir, root, part_plans, scale = plan
            cw, ch = canvas_size(root)
            ax, ay = parse_pair(root.get("data-anchor"), "data-anchor", asset["id"])
            rig = {
                "asset": asset["id"],
                "rig": root.get("data-rig", "humanoid"),
                "canvas": [cw, ch],
                "anchor": [ax, ay],
                "ppu": asset.get("ppu", 128) * scale,
                "parts": [],
            }
            for pp in part_plans:
                if not results.get(pp["tmp_png"], {}).get("ok"):
                    continue
                g = pp["g"]
                img, left, top = crop_to_content(Image.open(pp["tmp_png"]), int(CROP_PADDING * scale))
                if img is None:
                    print(f"[warn] {asset['id']}: part '{pp['name']}' is empty")
                    continue
                img = dilate_edges(img)
                file_name = f"{asset['id']}__{pp['name']}.png"
                out_png = os.path.join(out_dir, file_name)
                img.save(out_png, optimize=True)
                px, py = parse_pair(g.get("data-pivot"), "data-pivot", asset["id"])
                spx, spy = px * scale, py * scale
                entry = {
                    "name": pp["name"],
                    "parent": g.get("data-parent", "root"),
                    "z": int(float(g.get("data-z", "0"))),
                    "sprite": file_name,
                    "pivotCanvas": [px, py],
                    "pivot": [(spx - left) / img.width, 1 - (spy - top) / img.height],
                    "size": [img.width, img.height],
                }
                for key in ("hand", "grip", "tip", "muzzle"):
                    if g.get(f"data-{key}"):
                        entry[key] = parse_pair(g.get(f"data-{key}"), f"data-{key}", asset["id"])
                rig["parts"].append(entry)
                if not check_png(out_png):
                    print(f"[BAD-PNG] {out_png}")
                    problems += 1
            rig["parts"].sort(key=lambda p: p["z"])
            with open(os.path.join(out_dir, f"{asset['id']}.rig.json"), "w", encoding="utf-8") as f:
                json.dump(rig, f, indent=2)
            print(f"[exported] {asset['id']} rig with {len(rig['parts'])} parts")

    print(f"Done: {len(assets)} assets, {problems} problems.")
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
