"""Generates the DalaranProxy icon: a "D" with a tower passing through it.

    pip install Pillow
    python make_icon.py            -> DalaranProxy.ico (16-256 px) and icon.png (512 px)
"""
import math

from PIL import Image, ImageDraw, ImageFilter

S = 1024  # drawing size, downscaled for each icon size
BACKGROUND = (112, 56, 210)
LETTER = (232, 210, 255)
TOWER = (255, 214, 120)


def d_shape(left, top, xc, cy, r):
    """Points of a D: straight edges from 'left' to the bowl centre xc, then a half circle of radius r."""
    pts = [(left, top), (xc, top)]
    for i in range(181):
        a = math.radians(-90 + i)
        pts.append((xc + r * math.cos(a), cy + r * math.sin(a)))
    pts += [(xc, cy + r), (left, cy + r)]
    return pts


def draw():
    img = Image.new('RGBA', (S, S), (0, 0, 0, 0))
    background = Image.new('L', (S, S), 0)
    ImageDraw.Draw(background).rounded_rectangle([24, 24, S - 24, S - 24], radius=200, fill=255)
    img.paste(Image.new('RGBA', (S, S), BACKGROUND + (255,)), (0, 0), background)

    # the D, with the same stroke width all around
    t, r, straight = 116, 330, 160
    left = (S - (straight + r)) / 2 - 10
    top = (S - 2 * r) / 2
    xc, cy = left + straight, top + r
    letter = Image.new('L', (S, S), 0)
    ld = ImageDraw.Draw(letter)
    ld.polygon(d_shape(left, top, xc, cy, r), fill=255)
    ld.polygon(d_shape(left + t, top + t, xc, cy, r - t), fill=0)
    img.paste(Image.new('RGBA', (S, S), LETTER + (255,)), (0, 0), letter)

    # the tower, from below the bottom stroke to above the top stroke, dome in the counter
    cx = ((left + t) + (xc + r - t)) / 2 - 12
    w, base, tip = 70, cy + r + 48, top - 58
    dome_y, dome_r = cy - 20, 74
    tower = Image.new('L', (S, S), 0)
    td = ImageDraw.Draw(tower)
    td.rounded_rectangle([cx - w / 2, dome_y, cx + w / 2, base], radius=14, fill=255)
    td.ellipse([cx - dome_r, dome_y - dome_r * 1.25, cx + dome_r, dome_y + dome_r * 0.75], fill=255)
    td.polygon([(cx - 22, dome_y - dome_r * 1.05), (cx + 22, dome_y - dome_r * 1.05), (cx, tip)], fill=255)

    # a background-coloured gap where the tower crosses the D
    gap = tower.filter(ImageFilter.MaxFilter(29))
    img.paste(Image.new('RGBA', (S, S), BACKGROUND + (255,)), (0, 0), gap)
    img.paste(Image.new('RGBA', (S, S), TOWER + (255,)), (0, 0), tower)
    return img


if __name__ == '__main__':
    icon = draw()
    sizes = [(s, s) for s in (16, 24, 32, 48, 64, 128, 256)]
    icon.resize((256, 256), Image.LANCZOS).save('DalaranProxy.ico', sizes=sizes)
    icon.resize((512, 512), Image.LANCZOS).save('icon.png')
    print('wrote DalaranProxy.ico and icon.png')
