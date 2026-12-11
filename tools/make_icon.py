# KA Screen Recorder logotipi: app.ico, logo.png, tray ikonkalari
# python tools/make_icon.py <bold-font.ttf>
from PIL import Image, ImageDraw, ImageFont
import sys

def logo(size=1024):
    S = size
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle([40, 40, S-40, S-40], radius=220, fill=(24, 27, 34, 255))
    font = ImageFont.truetype(sys.argv[1], 400)
    t = "KA"
    bb = d.textbbox((0, 0), t, font=font)
    w = bb[2]-bb[0]
    d.text(((S-w)/2 - bb[0], 170 - bb[1]), t, font=font, fill="white")
    # yozish belgisi
    cx, cy, r = S/2, 770, 120
    d.ellipse([cx-r-34, cy-r-34, cx+r+34, cy+r+34], fill=(90, 32, 34, 255))
    d.ellipse([cx-r, cy-r, cx+r, cy+r], fill=(240, 82, 74, 255))
    return img

def dot(color):
    S = 256
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle([8, 8, S-8, S-8], radius=56, fill=(24, 27, 34, 255))
    d.ellipse([48, 48, S-48, S-48], fill=color)
    return img

sizes = [(16,16),(24,24),(32,32),(48,48),(64,64),(128,128),(256,256)]
L = logo()
L.save("src/KAScreenRecorder/app.ico", sizes=sizes)
L.resize((256, 256), Image.LANCZOS).save("ui/src/logo.png")
dot((240, 82, 74, 255)).save("src/KAScreenRecorder/rec.ico", sizes=sizes)
dot((245, 180, 0, 255)).save("src/KAScreenRecorder/pause.ico", sizes=sizes)
print("ok")
