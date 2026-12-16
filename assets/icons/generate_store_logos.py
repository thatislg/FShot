"""Sinh Store logos cho Partner Center (Store listing > Store logos).

Vẽ lại trực tiếp ở độ phân giải đích bằng draw_icon() trong generate_icon.py
(không phóng to từ ảnh 1024 px nên không bị mờ).

Usage:  python generate_store_logos.py
Output: ../../store/logos/
  - FShot-BoxArt-1x1-2160.png   : 1:1 Box art (2160x2160)
  - FShot-BoxArt-1x1-1080.png   : 1:1 Box art (1080x1080), dự phòng
  - FShot-AppTile-1x1-300.png   : 1:1 App tile icon (300x300)
  - FShot-Poster-2x3-1440x2160.png / FShot-Poster-2x3-720x1080.png : 2:3 Poster art
"""

from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

from generate_icon import draw_icon, SS, BLUE, DARK, ORANGE

OUT_DIR = Path(__file__).resolve().parent.parent.parent / "store" / "logos"

TARGETS = [
    ("FShot-BoxArt-1x1-2160.png", 2160),
    ("FShot-BoxArt-1x1-1080.png", 1080),
    ("FShot-AppTile-1x1-300.png", 300),
]


POSTERS = [
    ("FShot-Poster-2x3-1440x2160.png", 1440, 2160),
    ("FShot-Poster-2x3-720x1080.png", 720, 1080),
]

# Font đậm: thử font Windows trước, rồi font Linux.
FONT_CANDIDATES = [
    "C:/Windows/Fonts/segoeuib.ttf",
    "C:/Windows/Fonts/arialbd.ttf",
    "/usr/share/fonts/truetype/google-fonts/Poppins-Bold.ttf",
    "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf",
]


def load_font(px: int) -> ImageFont.FreeTypeFont:
    for path in FONT_CANDIDATES:
        if Path(path).exists():
            return ImageFont.truetype(path, px)
    return ImageFont.load_default(px)


def poster(width: int, height: int) -> Image.Image:
    """Nền gradient xanh nhạt -> trắng, icon ở giữa phía trên, chữ F-Shot bên dưới."""
    top = (214, 241, 252)
    bottom = (255, 255, 255)
    bg = Image.new("RGB", (width, height))
    px = bg.load()
    for y in range(height):
        t = y / (height - 1)
        c = tuple(round(top[i] + (bottom[i] - top[i]) * t) for i in range(3))
        for x in range(width):
            px[x, y] = c
    img = bg.convert("RGBA")

    icon_size = round(width * 0.62)
    icon = draw_icon(icon_size * SS).resize((icon_size, icon_size), Image.LANCZOS)
    icon_y = round(height * 0.24)
    img.alpha_composite(icon, ((width - icon_size) // 2, icon_y))

    d = ImageDraw.Draw(img)
    font = load_font(round(width * 0.17))
    text = "F-Shot"
    tw = d.textlength(text, font=font)
    ty = icon_y + icon_size + round(height * 0.05)
    d.text(((width - tw) / 2, ty), text, font=font, fill=DARK)

    # Gạch nhấn màu cam dưới chữ
    bar_w, bar_h = round(width * 0.16), max(4, round(height * 0.006))
    by = ty + round(width * 0.17 * 1.25)
    d.rounded_rectangle([(width - bar_w) / 2, by, (width + bar_w) / 2, by + bar_h], radius=bar_h / 2, fill=ORANGE)
    return img.convert("RGB")


def main() -> None:
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    for name, size in TARGETS:
        big = draw_icon(size * SS)
        img = big.resize((size, size), Image.LANCZOS)
        img.save(OUT_DIR / name)
        print(f"{name:32s} {size}x{size}")
    for name, w, h in POSTERS:
        poster(w, h).save(OUT_DIR / name)
        print(f"{name:32s} {w}x{h}")


if __name__ == "__main__":
    main()
