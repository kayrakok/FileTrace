"""Generates the FileTrace application icon (ICO + PNG) with Pillow. Run: python build/assets/make_icon.py"""
import math, os, sys
from PIL import Image, ImageDraw, ImageFilter

S = 1024
here = os.path.dirname(os.path.abspath(__file__))
root = os.path.abspath(os.path.join(here, "..", ".."))
out_ico = os.path.join(root, "src", "FileTrace.App", "Assets", "FileTrace.ico")
out_png = os.path.join(root, "src", "FileTrace.App", "Assets", "FileTrace.png")

def lerp(a, b, t): return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(len(a)))

def render(size=S):
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    k = size / S
    # Background: rounded graphite square with subtle vertical gradient.
    bg = Image.new("RGBA", (size, size))
    d = ImageDraw.Draw(bg)
    top, bottom = (44, 49, 58, 255), (21, 24, 29, 255)
    for y in range(size):
        d.line([(0, y), (size, y)], fill=lerp(top, bottom, y / size))
    mask = Image.new("L", (size, size), 0)
    ImageDraw.Draw(mask).rounded_rectangle([int(40*k), int(40*k), int(984*k), int(984*k)], radius=int(220*k), fill=255)
    img.paste(bg, (0, 0), mask)
    d = ImageDraw.Draw(img)
    # Thin highlight border.
    d.rounded_rectangle([int(40*k), int(40*k), int(984*k), int(984*k)], radius=int(220*k), outline=(255, 255, 255, 28), width=max(1, int(6*k)))

    # Document (folded corner).
    x0, y0, x1, y1, fold = 400*k, 210*k, 780*k, 700*k, 110*k
    doc = [(x0, y0), (x1 - fold, y0), (x1, y0 + fold), (x1, y1), (x0, y1)]
    d.polygon(doc, fill=(232, 236, 242, 255))
    d.polygon([(x1 - fold, y0), (x1 - fold, y0 + fold), (x1, y0 + fold)], fill=(176, 186, 200, 255))
    for i, w in enumerate([0.62, 0.78, 0.5]):
        yy = y0 + 230*k + i * 85*k
        d.rounded_rectangle([x0 + 60*k, yy, x0 + 60*k + (x1 - x0 - 120*k) * w, yy + 34*k], radius=int(17*k), fill=(150, 162, 180, 255))

    # Blue trace: dotted curved path leading from bottom-left to the document.
    blue = (59, 130, 246, 255)
    pts = []
    for i in range(0, 101):
        t = i / 100
        # cubic bezier
        p0, p1, p2, p3 = (190*k, 830*k), (250*k, 560*k), (380*k, 900*k), (560*k, 760*k)
        x = (1-t)**3*p0[0] + 3*(1-t)**2*t*p1[0] + 3*(1-t)*t*t*p2[0] + t**3*p3[0]
        y = (1-t)**3*p0[1] + 3*(1-t)**2*t*p1[1] + 3*(1-t)*t*t*p2[1] + t**3*p3[1]
        pts.append((x, y))
    for i in range(0, 100, 12):
        x, y = pts[i]
        r = (16 + i * 0.12) * k
        d.ellipse([x - r, y - r, x + r, y + r], fill=blue)
    # Location pin ring at the document.
    cx, cy, r = 560*k, 760*k, 70*k
    d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=blue)
    d.ellipse([cx - r*0.45, cy - r*0.45, cx + r*0.45, cy + r*0.45], fill=(232, 236, 242, 255))
    return img

big = render(S)
big.save(out_png)
sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
big.save(out_ico, sizes=[(s, s) for s in sizes])
print("written", out_ico)
