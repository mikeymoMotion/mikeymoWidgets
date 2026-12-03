# Draws the HexPicker icon: a 6-segment color-wheel hexagon with a white crosshair, on transparent.
# Usage: python3 make_icon.py  (needs Pillow; writes app.ico and preview_hex.png to the current folder)
from PIL import Image, ImageDraw
import math
COLS = ["FF3B30", "FF9500", "FFCC00", "34C759", "007AFF", "AF52DE"]  # clockwise from the top vertex
def rgb(h): return tuple(int(h[i:i+2], 16) for i in (0, 2, 4)) + (255,)
def make(n):
    SS = 8; S = n * SS
    im = Image.new("RGBA", (S, S), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    c = S / 2; R = S * 0.49
    pts = [(c + R * math.cos(math.radians(60 * i - 90)), c + R * math.sin(math.radians(60 * i - 90))) for i in range(6)]
    for i in range(6):
        d.polygon([(c, c), pts[i], pts[(i + 1) % 6]], fill=rgb(COLS[i]))
    # Crosshair proportions from the reference art; bars are kept >= ~1.1 px at tiny sizes.
    t = max(0.051 * R, 1.1 * SS) / 2
    arm = 0.58 * R
    white = (255, 255, 255, 255)
    d.rectangle([c - t, c - arm, c + t, c + arm], fill=white)
    d.rectangle([c - arm, c - t, c + arm, c + t], fill=white)
    rc = max(0.15 * R, 2.2 * SS)
    d.ellipse([c - rc, c - rc, c + rc, c + rc], fill=white)
    return im.resize((n, n), Image.LANCZOS)
sizes = (16, 20, 24, 32, 40, 48, 64, 128, 256)
imgs = [make(s) for s in sizes]
imgs[-1].save("app.ico", sizes=[(i.width, i.height) for i in imgs], append_images=imgs[:-1])
W = sum(sizes) + 10 * len(sizes) + 10
sheet = Image.new("RGB", (W, 540), (240, 240, 240)); ImageDraw.Draw(sheet).rectangle([0, 270, W, 540], fill=(32, 32, 32))
x = 10
for im in imgs:
    for yo in (0, 270): sheet.paste(im, (x, yo + 10), im)
    x += im.width + 10
sheet.save("preview_hex.png")
