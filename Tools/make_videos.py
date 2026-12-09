"""Make the 2042 menu videos from the frames recorded in Unity.

Input : Recordings/frames/<clip>/0000.jpg ...   (Unity: Subject 22 > Record Menu Videos, 1920 x 1080, 30 fps)
Output: Assets/_Project/Resources/Menu/Video/title_intro.mp4   the title animation shown after the intro cutscene:
                                                         zoom in to the island, the blast rays draw out and turn
                                                         clockwise, 2042 fades in, the gold streaks sweep out,
                                                         then the tagline; it ends on the poster_title framing.
        (montage: the menu background video, cut by hand from Recordings/clips; see montage())

Needs Python 3 with Pillow and imageio-ffmpeg (pip install pillow imageio-ffmpeg). From the repo root:
    python Tools/make_videos.py            (both)
    python Tools/make_videos.py title      (or: montage)
"""
import math
import os
import subprocess
import sys

from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import make_posters as mp  # noqa: E402  (grade, gradient, title_block)

ROOT = mp.ROOT
FRAMES = os.path.join(ROOT, "Recordings", "frames")
OUT = os.path.join(ROOT, "Assets", "_Project", "Resources", "Menu", "Video")
FPS = 30

# Montage edit: clip, seconds used (from the middle of the recording), playback speed.
MONTAGE = [
    ("m01_island", 2.2, 1.0), ("m02_vegetation", 1.8, 1.15), ("m03_radiotower", 2.0, 1.1), ("m04_town", 2.0, 1.1),
    ("m05_wolf", 2.0, 1.0), ("m06_toxicpond", 2.0, 1.1), ("m07_cave", 2.2, 1.1), ("m08_bear", 2.0, 1.0),
    ("m09_lake", 2.0, 1.1), ("m10_waterfall", 2.0, 1.0), ("m11_church", 2.4, 1.1), ("m13_port_inside", 2.0, 1.15),
    ("m14_bunker_inside", 2.0, 1.1), ("m15_trees_wind", 2.0, 1.0), ("m16_campfire", 2.0, 1.0),
    ("m12_lighthouse", 2.4, 1.1), ("m17_daynight", 4.0, 1.0),
]

# The same look as the posters (make_posters.grade), done by ffmpeg: contrast, cool shadows / warm highlights,
# a little less colour, a vignette and fine moving grain.
GRADE = ("eq=contrast=1.12:brightness=-0.015:saturation=0.9,"
         "colorbalance=rs=-0.05:gs=-0.01:bs=0.05:rh=0.05:gh=0.02:bh=-0.05,"
         "vignette=angle=PI/4.6,noise=alls=5:allf=t")


def ffmpeg():
    import imageio_ffmpeg
    return imageio_ffmpeg.get_ffmpeg_exe()


def frames_of(clip):
    d = os.path.join(FRAMES, clip)
    return sorted(os.path.join(d, f) for f in os.listdir(d) if f.endswith(".jpg"))


def smooth(t):
    t = min(1.0, max(0.0, t))
    return t * t * (3 - 2 * t)


def between(t, a, b):
    return smooth((t - a) / (b - a))


def title():
    """Zoom (title_zoom), then hold (title_hold) under the animated title. Times are seconds from the start."""
    src = frames_of("title_zoom") + frames_of("title_hold")
    tmp = os.path.join(ROOT, "Recordings", "title_out")
    os.makedirs(tmp, exist_ok=True)
    for f in os.listdir(tmp):
        os.remove(os.path.join(tmp, f))
    W, H = mp.W, mp.H
    top, bottom = mp.gradient((W, H), 120, 0), mp.gradient((W, H), 0, 170)
    for i, path in enumerate(src):
        t = i / FPS
        im = mp.grade(Image.open(path).convert("RGB"), warm=1.2)
        im = mp.darken(im, 0.18 * between(t, 1.5, 3.5)).convert("RGBA")
        k = between(t, 1.0, 3.5)
        if k > 0:
            im.alpha_composite(Image.blend(Image.new("RGBA", (W, H)), top, k))
            im.alpha_composite(Image.blend(Image.new("RGBA", (W, H)), bottom, k))
        # Rays: draw out from the ring 3.0-4.2 s, turn clockwise all the time (9 deg / s).
        mp.title_block(im, W // 2, H // 2 - 20, 1.0, "TEN YEARS UNDERGROUND.  ONE WAY OFF.",
                       rot=math.radians(9.0) * t,
                       burst_a=between(t, 3.0, 3.8), burst_grow=between(t, 3.0, 4.2),
                       name_a=between(t, 3.6, 4.8), name_zoom=1.0 + 0.12 * (1 - between(t, 3.6, 5.0)),
                       streak=between(t, 4.3, 5.1), tag_a=between(t, 5.2, 6.2))
        # Fade up from black at the start (the cutscene ends on black).
        if t < 0.8:
            im = Image.blend(Image.new("RGBA", (W, H), (0, 0, 0, 255)), im, smooth(t / 0.8))
        im.convert("RGB").save(os.path.join(tmp, f"{i:04d}.jpg"), quality=95)
        if i % 30 == 0:
            print(f"title frame {i}/{len(src)}")
    os.makedirs(OUT, exist_ok=True)
    out = os.path.join(OUT, "title_intro.mp4")
    subprocess.run([ffmpeg(), "-y", "-loglevel", "error", "-framerate", str(FPS), "-i", os.path.join(tmp, "%04d.jpg"),
                    "-c:v", "libx264", "-preset", "slow", "-crf", "23", "-pix_fmt", "yuv420p", "-movflags", "+faststart",
                    "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709", out], check=True)
    print("wrote", os.path.relpath(out, ROOT))


def montage():
    args, parts = [ffmpeg(), "-y", "-loglevel", "error"], []
    for n, (clip, secs, speed) in enumerate(MONTAGE):
        fs = frames_of(clip)
        need = int(secs * speed * FPS)
        start = max(0, (len(fs) - need) // 2)
        args += ["-start_number", str(start), "-framerate", str(FPS), "-i", os.path.join(FRAMES, clip, "%04d.jpg")]
        parts.append(f"[{n}:v]trim=end_frame={need},setpts=(PTS-STARTPTS)/{speed},fps={FPS}[v{n}]")
    total = sum(s for _, s, _ in MONTAGE)
    chain = ";".join(parts) + ";" + "".join(f"[v{n}]" for n in range(len(MONTAGE))) + \
        f"concat=n={len(MONTAGE)}:v=1:a=0,{GRADE},fade=t=in:st=0:d=0.6,fade=t=out:st={total - 0.8:.2f}:d=0.8[out]"
    os.makedirs(OUT, exist_ok=True)
    out = os.path.join(OUT, "menu_montage.mp4")
    args += ["-filter_complex", chain, "-map", "[out]", "-c:v", "libx264", "-preset", "slow", "-crf", "21",
             "-pix_fmt", "yuv420p", "-movflags", "+faststart", out]
    subprocess.run(args, check=True)
    print("wrote", os.path.relpath(out, ROOT), f"({total:.1f} s)")


if __name__ == "__main__":
    which = sys.argv[1] if len(sys.argv) > 1 else "all"
    if which in ("all", "title"):
        title()
    if which in ("all", "montage"):
        montage()
