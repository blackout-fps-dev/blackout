# Souq shop signs: Arabic plates in the local visual idiom, drawn with the fonts the game already
# ships (Tajawal + Noto Naskh). No real brand is reproduced; the names are invented Egyptian ones.
from PIL import Image, ImageDraw, ImageFont
import os

OUT = 'Assets/Resources/Signs'
FONT_DIR = 'Assets/Resources/Fonts'
W, H = 640, 200

SIGNS = [
    ("souq_01", "فول وطعمية الأسطورة", (18, 84, 58), (255, 232, 170)),
    ("souq_02", "سمك بلطي طازة", (12, 44, 92), (200, 232, 255)),
    ("souq_03", "خضار وفاكهة النور", (34, 92, 30), (240, 255, 210)),
    ("souq_04", "عطارة الحاج سيد", (96, 44, 18), (255, 224, 160)),
    ("souq_05", "أقمشة الأمانة", (72, 16, 40), (255, 210, 220)),
    ("souq_06", "كشرى التحرير", (110, 74, 12), (255, 240, 190)),
    ("souq_07", "مشويات الشرق", (60, 14, 14), (255, 200, 150)),
    ("souq_08", "عصير قصب النيل", (16, 78, 60), (210, 255, 220)),
    ("souq_09", "مكتبة المعرفة", (24, 30, 66), (225, 230, 255)),
    ("souq_10", "بقالة الهنا", (88, 24, 24), (255, 236, 200)),
    ("souq_11", "بطاطس الشطة", (120, 52, 8), (255, 244, 180)),
    ("souq_12", "مخبز أبو خالد", (78, 58, 26), (255, 240, 205)),
]

os.makedirs(OUT, exist_ok=True)
taj = os.path.join(FONT_DIR, 'Tajawal-Regular.ttf')
naskh = os.path.join(FONT_DIR, 'NotoNaskhArabic.ttf')

for i, (name, text, plate, ink) in enumerate(SIGNS):
    img = Image.new('RGB', (W, H), plate)
    d = ImageDraw.Draw(img)
    # plate edge and a lit inner rule, the way a painted tin sign is framed
    d.rectangle([0, 0, W - 1, H - 1], outline=tuple(min(255, c + 60) for c in plate), width=6)
    d.rectangle([14, 14, W - 15, H - 15], outline=tuple(max(0, c - 12) for c in plate), width=2)
    # a small painted mark at the left, standing in for the shop's emblem
    cx, cy, r = 50, H // 2, 24
    d.ellipse([cx - r, cy - r, cx + r, cy + r], outline=ink, width=4)
    d.ellipse([cx - r + 9, cy - r + 9, cx + r - 9, cy + r - 9], fill=tuple(max(0, c - 18) for c in plate))
    # the name, shrunk until it fits the plate: a sign is painted to its board, not clipped by it
    face = taj if i % 2 == 0 else naskh
    room = W - 60 - 92
    size = 92
    while size > 34:
        f = ImageFont.truetype(face, size)
        if d.textlength(text, font=f, direction="rtl", language="ar") <= room: break
        size -= 4
    d.text((W - 34, H // 2 - 4), text, font=f, fill=ink, anchor="rm", direction="rtl", language="ar")
    img.save(os.path.join(OUT, name + '.png'))

# one contact sheet so the whole set can be read at a glance
cols, rows = 2, len(SIGNS)
sheet = Image.new('RGB', (W * cols + 30, (H + 10) * rows + 10), (14, 15, 18))
for i, (name, text, plate, ink) in enumerate(SIGNS):
    im = Image.open(os.path.join(OUT, name + '.png'))
    sheet.paste(im, (10 + (i % cols) * (W + 10), 10 + (i // cols) * (H + 10)))
sheet.save('/downloads/district/souq-signs-b.png')
print('signs written:', len(SIGNS), 'sheet:', sheet.size)
