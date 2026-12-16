"""Sinh Store logos cho Partner Center (Store listing > Store logos).

Vẽ lại trực tiếp ở độ phân giải đích bằng draw_icon() trong generate_icon.py
(không phóng to từ ảnh 1024 px nên không bị mờ).

Usage:  python generate_store_logos.py
Output: ../../store/logos/
  - FShot-BoxArt-1x1-2160.png   : 1:1 Box art (2160x2160)
  - FShot-BoxArt-1x1-1080.png   : 1:1 Box art (1080x1080), dự phòng
  - FShot-AppTile-1x1-300.png   : 1:1 App tile icon (300x300)
"""

from pathlib import Path
from PIL import Image

from generate_icon import draw_icon, SS

OUT_DIR = Path(__file__).resolve().parent.parent.parent / "store" / "logos"

TARGETS = [
    ("FShot-BoxArt-1x1-2160.png", 2160),
    ("FShot-BoxArt-1x1-1080.png", 1080),
    ("FShot-AppTile-1x1-300.png", 300),
]


def main() -> None:
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    for name, size in TARGETS:
        big = draw_icon(size * SS)
        img = big.resize((size, size), Image.LANCZOS)
        img.save(OUT_DIR / name)
        print(f"{name:32s} {size}x{size}")


if __name__ == "__main__":
    main()
