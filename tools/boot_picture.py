"""Draws assets/textures/boot.png, what the window shows while the engine starts: python tools/boot_picture.py

The cover of the race program on the green of the curtain, in the game's own fonts. Needs Pillow.
"""
import os
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
FONTS = os.path.join(ROOT, "assets", "fonts")
GREEN, PAPER, BRASS, LIGHT = "#12261B", "#F3E9D2", "#B8893B", "#E3C27A"  # Skin.cs
W, H, SCALE = 1600, 900, 4  # drawn large, then made smaller, for clean edges


def font(name, size, weight=None):
    made = ImageFont.truetype(os.path.join(FONTS, name), size * SCALE)
    if weight:
        made.set_variation_by_axes([weight])
    return made


picture = Image.new("RGB", (W * SCALE, H * SCALE), GREEN)
draw = ImageDraw.Draw(picture)


def line(text, y, face, colour, spaced=0):
    """One line in the middle of the picture, its letters `spaced` pixels further apart than usual."""
    widths = [draw.textlength(letter, font=face) + spaced * SCALE for letter in text] if spaced else [draw.textlength(text, font=face)]
    x = (W * SCALE - sum(widths) + spaced * SCALE) / 2
    for part, width in zip(text if spaced else [text], widths):
        draw.text((x, y * SCALE), part, font=face, fill=colour, anchor="ls")
        x += width


def rule(y):
    """The double rule of the program: a thick line and a thin one."""
    for top, thick in ((y, 3), (y + 6, 1)):
        draw.rectangle([(W / 2 - 250) * SCALE, top * SCALE, (W / 2 + 250) * SCALE, (top + thick) * SCALE - 1], fill=BRASS)


line("OFFICIAL PROGRAM", 318, font("BarlowCondensed-Medium.ttf", 19), LIGHT, spaced=2)
rule(336)
line("Untitled", 430, font("PlayfairDisplay.ttf", 84, 900), PAPER)
line("Horse Game", 512, font("PlayfairDisplay.ttf", 84, 900), PAPER)
rule(548)
line("The vans are on their way", 594, font("PlayfairDisplay-Italic.ttf", 24), LIGHT)

out = os.path.join(ROOT, "assets", "textures", "boot.png")
picture.resize((W, H), Image.LANCZOS).quantize(64, dither=Image.Dither.NONE).save(out, optimize=True)
print(out, os.path.getsize(out) // 1024, "KB")
