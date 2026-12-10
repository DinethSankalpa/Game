"""Make the end-credits video (scrolling credits, then the post-credits scientist scene).

Same look as the first credits video: gold headings in Barlow over the dark, blurred lighthouse shot, the
2042 logo at the top. Each team member gets their own block with what they did (from the PR history).
The music is the first credits video's soundtrack. The scientist clip (cutscene/Video Project 5.mp4) follows.

Needs Python 3 with Pillow and imageio-ffmpeg. From the repo root:
    python Tools/make_credits.py
Writes cutscene/2042_Credits_v2.mp4 and Assets/_Project/Resources/Cutscenes/credits.mp4 (played by the game).
"""
import os, subprocess, tempfile
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageEnhance
import imageio_ffmpeg

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
RES = os.path.join(ROOT, "Assets", "_Project", "Resources")
FONTS = os.path.join(RES, "Fonts")
W, H = 1920, 1080
GOLD, CREAM, DIM = (247, 197, 26), (247, 242, 230), (200, 194, 181)

def font(name, size): return ImageFont.truetype(os.path.join(FONTS, name), size)
F_HEAD = font("BarlowCondensed-Bold.ttf", 40)
F_NAME = font("Barlow-SemiBold.ttf", 52)
F_ROLE = font("BarlowCondensed-SemiBold.ttf", 34)
F_ITEM = font("Barlow-Medium.ttf", 30)
F_SMALL = font("Barlow-Medium.ttf", 25)
F_BIG = font("BarlowCondensed-Bold.ttf", 64)

TEAM = [
    ("Maneesha Herath", "Lead programmer and world builder", [
        "World and level building: the three islands, caves, bunkers and the waterfall descent",
        "Dressing islands 2 and 3; the bridge and the lighthouse isle",
        "The editor build pipeline (Build Steps) and the world verifier",
        "Player traversal: climbing, ledges, ladders, crawling, swimming, diving and grappling-hook ropes",
        "Combat and creature AI: melee, the bow, attack telegraphs, hit reactions and the death screen",
        "The animals: the eagle, the lake crocodile, animal voices and procedural leg motion",
        "Crafting, inventory, XP and levels, and the objective chain",
        "World map and fast travel, act gates, the Act IV boat and the Act V cave flood",
        "Waterfall effects, hand lights, trinkets and the Act VII beacon",
        "Play-test fixes",
    ]),
    ("Dineth Sankalpa", "Game director: story, design and presentation", [
        "Story and game design; play-testing and the feedback rounds",
        "Voice-line script and the hero's voice",
        "Cutscenes, the title and intro videos, video editing",
        "Start menu, saving, options and developer mode",
        "UI and HUD: health and stamina, act banners, tutorial cards, the weapon wheel",
        "Sound design: day/night cycle, ambience and sound effects",
        "Terrain creation: shaping, texture painting and trees",
        "Level art: stone ledges, the cave look, radioactive ponds, the port yard",
        "Props and the dead, the lighthouse ending, asset and texture sourcing",
    ]),
    ("Muditha Herath", "Gameplay programmer", [
        "The Morse-code decoder at the radio",
        "Loot and pickup timing",
        "Integrating the playable Act I into the team blockout",
        "Unity import and editor fixes",
    ]),
]

SECTIONS = [
    ("ORGANIZER-PROVIDED ASSETS", ["Bridge  ·  Wooden crate  ·  Power cable  ·  War radio, headphones and battery"]),
    ("UNITY ASSET STORE", [
        "Flooded Grounds — Sharp Accent", "Hills, Mountains and Lakes — Wizards Code",
        "Terrain Tools Sample Asset Pack — Unity Technologies", "Grass Flowers Pack Free — ALP  ·  Grass And Flowers Pack 1",
        "Simple Water Shader URP — IgniteCoders", "Medieval Tent Small — kawetofe", "Low Poly Street Pack",
        "Conifers [BOTD] — Forst", "Coconut Palm Tree Pack"]),
    ("3D MODELS", [
        "CGTrader (cgtrader.com) — royalty-free models",
        "Low Poly Eagle — iRahulRajput (Sketchfab, CC BY)  ·  Kitchen knife — CC0"]),
    ("SOUND EFFECTS", [
        "Pixabay (pixabay.com) — Pixabay Content License",
        "freesound_community  ·  dragon-studio  ·  universfield  ·  gingerleegalaxy_1  ·  tramp963",
        "soundreality  ·  soul_serenity_sounds  ·  yodguard  ·  virtualzero  ·  djartmusic  ·  karim_alaoui",
        "ribhavagrawal  ·  spinopel  ·  hasin2004  ·  alice_soundz  ·  nematoki"]),
    ("MUSIC AND VIDEO FOOTAGE", ["Pixabay (pixabay.com) — royalty free, edited by the team"]),
    ("HERO VOICE", ["ElevenLabs — \"Jacob L. - Action Hero & Adventure\""]),
    ("FONTS AND ICONS", ["Barlow — Jeremy Tribby (SIL Open Font License)", "Icons — game-icons.net (CC BY 3.0)"]),
    ("BUILT WITH", ["Unity 6  ·  Universal Render Pipeline  ·  Input System  ·  ProBuilder  ·  Shader Graph",
                    "WebGpuWater — AbstractOcclusion (MIT)", "Git  ·  GitHub  ·  Claude Code  ·  OpenAI Codex"]),
    ("SPECIAL THANKS", ["The competition organizers", "Every artist and sound designer whose free work made this game possible"]),
]


def roll():
    """The whole credit roll as one tall transparent image."""
    items = []   # (kind, text)
    logo = Image.open(os.path.join(RES, "Menu", "Logo", "logo_2042.png")).convert("RGBA")
    logo = logo.resize((560, int(logo.height * 560 / logo.width)))
    h = H + logo.height + 900
    for name, role, things in TEAM: h += 220 + 46 * len(things)
    for head, lines in SECTIONS: h += 150 + 44 * len(lines)
    h += H
    img = Image.new("RGBA", (W, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    def centre(y, text, f, col):
        w = d.textlength(text, font=f)
        d.text(((W - w) / 2 + 2, y + 2), text, font=f, fill=(0, 0, 0, 160))
        d.text(((W - w) / 2, y), text, font=f, fill=col)

    y = H * 0.55
    img.alpha_composite(logo, ((W - logo.width) // 2, int(y)))
    y += logo.height + 30
    centre(y, "A game by", F_ITEM, DIM); y += 46
    centre(y, "TEAM ASYLUM", F_BIG, CREAM); y += 180
    centre(y, "DEVELOPMENT TEAM", F_HEAD, GOLD); y += 90
    for name, role, things in TEAM:
        centre(y, name, F_NAME, CREAM); y += 64
        centre(y, role.upper(), F_ROLE, GOLD); y += 60
        for t in things:
            centre(y, t, F_ITEM, DIM); y += 46
        y += 90
    y += 40
    for head, lines in SECTIONS:
        centre(y, head, F_HEAD, GOLD); y += 70
        for t in lines:
            centre(y, t, F_SMALL if len(t) > 70 else F_ITEM, CREAM); y += 44
        y += 80
    y += 200
    centre(y, "Thank you for playing", F_BIG, CREAM); y += 100
    return img.crop((0, 0, W, int(y + H * 0.5)))


def background():
    bg = Image.open(os.path.join(RES, "Menu", "Backgrounds", "bg_lighthouse.png")).convert("RGB").resize((W, H))
    bg = bg.filter(ImageFilter.GaussianBlur(14))
    bg = ImageEnhance.Brightness(bg).enhance(0.32)
    return bg


def main():
    ff = imageio_ffmpeg.get_ffmpeg_exe()
    tmp = tempfile.mkdtemp()
    r = roll(); rp = os.path.join(tmp, "roll.png"); r.save(rp)
    bp = os.path.join(tmp, "bg.png"); background().save(bp)
    speed = 95.0                                   # pixels per second
    secs = (r.height - H * 0.5) / speed
    music = os.path.join(ROOT, "cutscene", "2042_Credits.mp4")
    lab = os.path.join(ROOT, "cutscene", "Video Project 5.mp4")
    roll_mp4 = os.path.join(tmp, "roll.mp4")
    subprocess.run([ff, "-y", "-loop", "1", "-i", bp, "-loop", "1", "-i", rp, "-stream_loop", "-1", "-i", music,
        "-filter_complex",
        f"[0:v][1:v]overlay=x=0:y='{H}*0.5-t*{speed}':shortest=0,format=yuv420p,fade=t=in:st=0:d=1.5,fade=t=out:st={secs-2:.2f}:d=2[v];"
        f"[2:a]afade=t=in:st=0:d=1,afade=t=out:st={secs-3:.2f}:d=3[a]",
        "-map", "[v]", "-map", "[a]", "-t", f"{secs:.2f}", "-r", "30", "-c:v", "libx264", "-crf", "20",
        "-preset", "medium", "-c:a", "aac", "-b:a", "192k", "-ar", "48000", roll_mp4], check=True)
    out = os.path.join(ROOT, "cutscene", "2042_Credits_v2.mp4")
    subprocess.run([ff, "-y", "-i", roll_mp4, "-i", lab, "-filter_complex",
        "[0:v]setsar=1[v0];[1:v]scale=1920:1080,setsar=1,fps=30[v1];[v0][0:a][v1][1:a]concat=n=2:v=1:a=1[v][a]",
        "-map", "[v]", "-map", "[a]", "-c:v", "libx264", "-crf", "20", "-preset", "medium", "-pix_fmt", "yuv420p",
        "-c:a", "aac", "-b:a", "192k", "-movflags", "+faststart", out], check=True)
    game = os.path.join(RES, "Cutscenes", "credits.mp4")
    import shutil; shutil.copyfile(out, game)
    print(f"{out}  ({secs:.0f} s of credits + the lab scene)")


if __name__ == "__main__":
    main()
