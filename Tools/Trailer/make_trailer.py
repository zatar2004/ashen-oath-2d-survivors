#!/usr/bin/env python3
"""Cuts the gameplay trailer from frames recorded by the game's TrailerRecorder.

    python Tools/Trailer/make_trailer.py <frames_root> [out.mp4]

<frames_root> holds s1..s5 folders of frame_00000.jpg (1920x1080, 30 fps) recorded with
`AshenOath.exe -trailer <dir> -recfrom <t> -recfor <s> ...`. Every shot is real gameplay; the
only additions are the Snuggy Lap intro movie, captions, an end card and the game's own music
and sound effects.
"""
import os
import subprocess
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
FPS = 30
W, H = 1920, 1080
FONT_TITLE = os.path.join(ROOT, "Assets", "Game", "Fonts", "BodoniModa.ttf")
FONT_BODY = os.path.join(ROOT, "Assets", "Game", "Fonts", "Almarai-ExtraBold.ttf")
INTRO = os.path.join(ROOT, "Assets", "StreamingAssets", "snuggy-lap-intro.mp4")
MUSIC = os.path.join(ROOT, "Assets", "Game", "Audio", "Music", "music_boss.ogg")
SFX = os.path.join(ROOT, "Assets", "Game", "Audio", "Sfx")


def ff_path(p):
    """Path escaped for use inside an ffmpeg filter argument."""
    return p.replace("\\", "/").replace(":", "\\:")


def caption(text, start, dur, size=78, y="h*0.80"):
    """Fades a caption in and out (seconds relative to the shot)."""
    a = f"if(lt(t,{start}),0,if(lt(t,{start}+0.25),(t-{start})/0.25,if(lt(t,{start}+{dur}-0.3),1,max(0,({start}+{dur}-t)/0.3))))"
    t = text.replace("'", "’").replace(":", "\\:")
    return (f"drawtext=fontfile='{ff_path(FONT_TITLE)}':text='{t}':fontsize={size}:fontcolor=0xF4D57E"
            f":borderw=4:bordercolor=0x1E1813:x=(w-text_w)/2:y={y}:alpha='{a}'")


# (folder, first frame, frame count, zoom, captions)
SHOTS = [
    ("s1", 0, 105, 1.00, []),                                                   # title screen
    ("s1", 182, 66, 1.00, [("CHOOSE YOUR BLESSINGS", 0.2, 2.0, 70, "h*0.88")]),  # level-up cards
    ("s1", 760, 120, 1.30, [("THE ECLIPSE HAS RISEN", 0.3, 3.4, 82, "h*0.80")]),
    ("s2", 0, 150, 1.30, [("22 WEAPONS AND RELICS", 0.4, 4.2, 82, "h*0.80")]),
    ("s2", 210, 150, 1.30, []),
    ("s3", 470, 300, 1.25, [("THE HOLLOW CASTELLAN", 0.4, 3.0, 82, "h*0.80"),
                            ("FACE ITS CHARGE", 3.9, 3.0, 70, "h*0.82")]),
    ("s4", 0, 75, 1.25, []),                                                    # wall of fire
    ("s5", 100, 300, 1.15, [("DEFY THE ECLIPSE REGENT", 0.3, 4.6, 82, "h*0.80")]),
    ("s5", 836, 64, 1.00, []),                                                  # victory screen
]
END_CARD = 4.5
INTRO_LEN = 3.8


def run(cmd):
    p = subprocess.run(cmd, capture_output=True, text=True)
    if p.returncode != 0:
        print(" ".join(cmd)[:600])
        print(p.stderr[-3000:])
        sys.exit(1)


def main():
    frames_root = sys.argv[1]
    out = sys.argv[2] if len(sys.argv) > 2 else os.path.join(ROOT, "Docs", "Marketing", "AshenOath_Trailer.mp4")
    tmp = os.path.join(frames_root, "_parts")
    os.makedirs(tmp, exist_ok=True)
    os.makedirs(os.path.dirname(out), exist_ok=True)
    parts = []

    # 1. Studio intro movie (video only here; its sound is mixed below).
    p = os.path.join(tmp, "p00.mp4")
    run(["ffmpeg", "-y", "-v", "error", "-i", INTRO, "-t", str(INTRO_LEN), "-an",
         "-vf", f"scale={W}:{H},fps={FPS},fade=t=out:st={INTRO_LEN - 0.35}:d=0.35,format=yuv420p",
         "-c:v", "libx264", "-preset", "medium", "-crf", "16", p])
    parts.append((p, INTRO_LEN))

    # 2. Gameplay shots.
    for i, (folder, start, count, zoom, caps) in enumerate(SHOTS, start=1):
        p = os.path.join(tmp, f"p{i:02d}.mp4")
        dur = count / FPS
        cw, ch = int(W / zoom) // 2 * 2, int(H / zoom) // 2 * 2
        vf = [f"crop={cw}:{ch}:(iw-{cw})/2:(ih-{ch})/2", f"scale={W}:{H}:flags=lanczos"]
        vf += [caption(*c) for c in caps]
        vf += [f"fade=t=in:st=0:d=0.12", f"fade=t=out:st={dur - 0.12:.3f}:d=0.12", "format=yuv420p"]
        run(["ffmpeg", "-y", "-v", "error", "-framerate", str(FPS), "-start_number", str(start),
             "-i", os.path.join(frames_root, folder, "frame_%05d.jpg"), "-frames:v", str(count),
             "-vf", ",".join(vf), "-c:v", "libx264", "-preset", "medium", "-crf", "16", "-r", str(FPS), p])
        parts.append((p, dur))

    # 3. End card: title, tagline, studio credit.
    p = os.path.join(tmp, "p99.mp4")
    a = f"if(lt(t,0.4),t/0.4,if(lt(t,{END_CARD}-0.6),1,max(0,({END_CARD}-t)/0.6)))"
    card = [
        f"drawtext=fontfile='{ff_path(FONT_TITLE)}':text='ASHEN OATH':fontsize=150:fontcolor=0xF4D57E:borderw=3:bordercolor=0x1E1813:x=(w-text_w)/2:y=h*0.30:alpha='{a}'",
        f"drawtext=fontfile='{ff_path(FONT_TITLE)}':text='THE LAST VIGIL':fontsize=58:fontcolor=0xD8C7A1:x=(w-text_w)/2:y=h*0.50:alpha='{a}'",
        f"drawtext=fontfile='{ff_path(FONT_BODY)}':text='Survive the eclipse  ·  PC':fontsize=40:fontcolor=0xEEE4CC:x=(w-text_w)/2:y=h*0.62:alpha='{a}'",
        f"drawtext=fontfile='{ff_path(FONT_BODY)}':text='Created by Snuggy Lap':fontsize=36:fontcolor=0x93A6B9:x=(w-text_w)/2:y=h*0.84:alpha='{a}'",
        "format=yuv420p",
    ]
    run(["ffmpeg", "-y", "-v", "error", "-f", "lavfi", "-i", f"color=c=0x15100D:s={W}x{H}:r={FPS}:d={END_CARD}",
         "-vf", ",".join(card), "-c:v", "libx264", "-preset", "medium", "-crf", "16", p])
    parts.append((p, END_CARD))

    # 4. Concatenate video.
    lst = os.path.join(tmp, "list.txt")
    with open(lst, "w", encoding="utf-8") as f:
        for p, _ in parts:
            f.write(f"file '{p.replace(os.sep, '/')}'\n")
    video = os.path.join(tmp, "video.mp4")
    run(["ffmpeg", "-y", "-v", "error", "-f", "concat", "-safe", "0", "-i", lst, "-c", "copy", video])

    # 5. Audio: intro sound, then the boss theme, with effects on key beats.
    starts, t = [], 0.0
    for _, d in parts:
        starts.append(t)
        t += d
    total = t
    gameplay = starts[1]
    cues = [
        ("run_start.wav", starts[2] - 0.1, 0.55),
        ("level_up.wav", starts[2] + 0.2, 0.8),
        ("boss_arrival.wav", starts[6], 0.9),
        ("boss_charge.wav", starts[6] + 5.0, 0.8),
        ("explosion_01.wav", starts[7], 0.8),
        ("boss_arrival.wav", starts[8], 0.75),
        ("explosion_02.wav", starts[8] + 2.0, 0.7),
        ("victory.wav", starts[9], 1.0),
    ]
    inputs = ["-i", INTRO, "-i", MUSIC]
    filt = [f"[1:a]atrim=0:{INTRO_LEN},afade=t=out:st={INTRO_LEN - 0.4}:d=0.4,volume=1.0[intro]",
            f"[2:a]atrim=0:{total - gameplay},afade=t=in:st=0:d=0.3,afade=t=out:st={starts[9] - gameplay + 0.5}:d=2.5,"
            f"volume=0.85,adelay={int(gameplay * 1000)}|{int(gameplay * 1000)}[mus]"]
    labels = ["[intro]", "[mus]"]
    for k, (name, at, vol) in enumerate(cues):
        inputs += ["-i", os.path.join(SFX, name)]
        ms = int(max(0.0, at) * 1000)
        filt.append(f"[{k + 3}:a]volume={vol},adelay={ms}|{ms}[s{k}]")
        labels.append(f"[s{k}]")
    filt.append(f"{''.join(labels)}amix=inputs={len(labels)}:normalize=0:dropout_transition=0,"
                f"alimiter=limit=0.95,atrim=0:{total},afade=t=out:st={total - 1.0}:d=1.0[a]")
    run(["ffmpeg", "-y", "-v", "error", "-i", video] + inputs +
        ["-filter_complex", ";".join(filt), "-map", "0:v", "-map", "[a]",
         "-c:v", "copy", "-c:a", "aac", "-b:a", "192k", "-ar", "48000", "-ac", "2", "-shortest",
         "-movflags", "+faststart", out])
    print(f"Wrote {out} ({total:.1f} s)")


if __name__ == "__main__":
    main()
