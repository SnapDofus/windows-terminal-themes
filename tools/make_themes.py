"""Génère res/themes/<id>/theme.json pour les thèmes intégrés, et l'image procédurale du thème Matrix.

Usage : python tools/make_themes.py <dossier res/themes>
"""
import json
import os
import random
import sys

from PIL import Image, ImageDraw, ImageFont

ROOT = sys.argv[1]

KEYS = ["background", "foreground", "cursorColor", "selectionBackground",
        "black", "red", "green", "yellow", "blue", "purple", "cyan", "white",
        "brightBlack", "brightRed", "brightGreen", "brightYellow",
        "brightBlue", "brightPurple", "brightCyan", "brightWhite"]
PKEYS = ["brackets", "segment1", "segment2", "segment3", "segment4", "text", "time", "root"]


def theme(tid, name, desc, palette, prompt, image):
    t = {
        "id": tid,
        "name": name,
        "description": desc,
        "windowOpacity": 85,
        "palette": dict(zip(KEYS, palette.split())),
        "prompt": dict(zip(PKEYS, prompt.split())),
        "image": image,
    }
    d = os.path.join(ROOT, tid)
    os.makedirs(d, exist_ok=True)
    with open(os.path.join(d, "theme.json"), "w", encoding="utf-8") as f:
        json.dump(t, f, ensure_ascii=False, indent=2)


def img(file, top=0.05, bottom=0.90, pad=0.15, opacity=0.8, threshold=22, softness=110, fade=0.35):
    return {"file": file, "cropTop": top, "cropBottom": bottom, "padRight": pad, "opacity": opacity,
            "threshold": threshold, "softness": softness, "fadeLeft": fade}


theme("hacker-violet", "Hacker violet", "Le thème d'origine : couleurs Aurelia et hacker masqué.",
      "#1A1A1A #EA549F #EA549F #714896 #000000 #E92888 #4EC9B0 #CE9178 #579BD5 #714896 #00B6D6 #EAEAEA "
      "#797979 #EB2A88 #1AD69C #E9AD95 #9CDCFE #975EAB #2BC4E2 #EAEAEA",
      "#FF23FF #7F00FF #9F33FF #C1137B #E92887 #FFFFFF #007ACC #B5B50D",
      img("image.jpg", top=0.07, bottom=0.80, pad=0.18))

theme("matrix-vert", "Matrix vert", "Pluie de caractères verts sur fond noir.",
      "#0A0F0A #33FF66 #00FF41 #1E5631 #000000 #D14D41 #00C83A #B8D33B #3FA37A #6FB05C #2DD4A6 #C8F7C5 "
      "#3D5C45 #FF6B5E #00FF41 #D4FF5E #5EE0A3 #9BE89B #7DFFD4 #E8FFE8",
      "#00FF41 #0B6E2F #128C3E #1AA84B #22C55E #E8FFE8 #7DFFD4 #D4FF5E",
      img("image.png", top=0.0, bottom=1.0, pad=0.05, opacity=0.95, threshold=8, softness=140, fade=0.45))

theme("cyberpunk-neon", "Cyberpunk néon", "Jaune, cyan et rose néon, ambiance « Game Over ».",
      "#0D0B14 #00F0FF #FCEE0A #3B1F5C #000000 #FF2A6D #05FFA1 #FCEE0A #01C5FF #D300C5 #00F0FF #E6E6F0 "
      "#5A5470 #FF5C8D #5CFFC4 #FFF566 #6BDCFF #F06BFF #7DF9FF #FFFFFF",
      "#FCEE0A #D300C5 #00A8C6 #FF2A6D #7A00FF #FFFFFF #00F0FF #FCEE0A",
      img("image.jpg", top=0.0, bottom=0.97))

theme("rouge-sombre", "Rouge sombre", "Rouge sang et noir, ambiance « red team ».",
      "#120A0A #F2D7D7 #FF2B2B #5C1414 #000000 #E0201B #8FB573 #D9A441 #7A8FBF #B0466C #6FA8A8 #D8CCCC "
      "#5C4545 #FF4D4D #A8D08D #F2C46D #9AB0E0 #D9668F #8CC8C8 #FFFFFF",
      "#FF2B2B #7A0E0E #A31515 #C41E1E #E02B2B #FFFFFF #FF8080 #F2C46D",
      img("image.jpg", top=0.0, bottom=0.85))

theme("bleu-ocean", "Bleu océan", "Bleus glacés avec une touche de rose néon.",
      "#0A1020 #CFE8FF #5CC8FF #1E3A5F #0A0F1A #FF4F8B #4FD6BE #FFD580 #3D8BFF #A77BFF #3DD6FF #DCEBFF "
      "#4A5A78 #FF7AA8 #7FF0D9 #FFE6A8 #7AB2FF #C6A6FF #8AE9FF #FFFFFF",
      "#5CC8FF #0B3D91 #1565C0 #E0407B #7B4DFF #FFFFFF #8AE9FF #FFD580",
      img("image.jpg", top=0.0, bottom=0.92))

theme("joker-electrique", "Joker électrique", "Violet, bleu électrique et jaune, façon Joker.",
      "#100A18 #E5D4FF #F5E14B #3E2466 #000000 #FF3D6E #7CFF4F #F5E14B #4F7BFF #9D4DFF #4FD8FF #E6E0F5 "
      "#5E527A #FF6F95 #A6FF85 #FFF07A #7FA0FF #C08BFF #85E6FF #FFFFFF",
      "#F5E14B #5B1FA8 #7B2FD0 #2F5BFF #1FA84F #FFFFFF #85E6FF #FF3D6E",
      img("image.jpg", top=0.0, bottom=0.92))


# --- Image procédurale Matrix -------------------------------------------------
def matrix_image(path, w=736, h=1308, seed=7):
    rnd = random.Random(seed)
    im = Image.new("RGB", (w, h), (0, 0, 0))
    dr = ImageDraw.Draw(im)
    size = 22
    try:
        font = ImageFont.truetype("C:/Windows/Fonts/consola.ttf", size)
    except OSError:
        font = ImageFont.load_default()
    chars = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ<>{}[]#$%&*+=?/\\|"
    step = size - 4
    cols = w // step
    rows = h // size + 1
    for c in range(cols):
        x = c * step
        used = set()
        for _ in range(rnd.randint(1, 2)):
            head = rnd.randint(0, rows + 8)
            length = rnd.randint(8, 34)
            depth = rnd.uniform(0.35, 1.0)        # colonnes plus ou moins lointaines
            cells = [head - k for k in range(length) if head - k >= 0]
            if any(r in used for r in cells):
                continue
            used.update(cells)
            for k in range(length):
                row = head - k
                if row < 0:
                    break
                y = row * size
                if y > h:
                    continue
                fade = (1 - k / length) * depth
                if k == 0:
                    color = (int(200 * depth), 255, int(200 * depth))   # tête presque blanche
                else:
                    color = (0, int(60 + 195 * fade), int(30 * fade))
                dr.text((x, y), rnd.choice(chars), font=font, fill=color)
    im.save(path)


matrix_image(os.path.join(ROOT, "matrix-vert", "image.png"))
print("ok")
