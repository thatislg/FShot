"""Sinh bộ icon chuẩn FreeDesktop `hicolor` cho F-Shot từ FShot-AppIcon-1024.png.

Mỗi kích thước là một file PNG riêng, đặt theo cấu trúc chuẩn:
    <size>x<size>/apps/<AppId>.png

Dùng chung cho .desktop, AppImage, .deb và Flatpak (Flathub yêu cầu icon
`apps/<AppId>.png` ở nhiều kích thước trong theme `hicolor`).

Usage:  python generate_hicolor_icons.py
Output: ../../packaging/linux/icons/hicolor/<size>x<size>/apps/org.fshot.FShot.png
"""

from pathlib import Path
from PIL import Image

HERE = Path(__file__).resolve().parent
SRC = HERE / "FShot-AppIcon-1024.png"
OUT = HERE.parent.parent / "packaging" / "linux" / "icons" / "hicolor"

APP_ID = "org.fshot.FShot"

# Kích thước chuẩn hicolor (điểm ảnh, vuông). Bổ sung 24 & 96 vì một số DE/dock dùng.
SIZES = [16, 24, 32, 48, 64, 96, 128, 256, 512]


def main() -> None:
    icon = Image.open(SRC).convert("RGBA")
    for size in SIZES:
        dest_dir = OUT / f"{size}x{size}" / "apps"
        dest_dir.mkdir(parents=True, exist_ok=True)
        resized = icon.resize((size, size), Image.LANCZOS)
        resized.save(dest_dir / f"{APP_ID}.png")
        print(f"{size}x{size}  ->  {dest_dir / (APP_ID + '.png')}")


if __name__ == "__main__":
    main()
