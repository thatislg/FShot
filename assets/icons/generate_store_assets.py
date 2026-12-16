"""Sinh bộ Visual Assets cho gói MSIX/Store từ FShot-AppIcon-1024.png.

Usage:  python generate_store_assets.py
Output: ../../FShot.Packaging/Images/*.png (ghi đè)

Kích thước theo hướng dẫn "App icon construction" của Microsoft:
  - Square44x44Logo (icon app/taskbar): scale-100..400 + targetsize-* (plated, unplated, lightunplated)
  - Square71x71 / 150x150 / 310x310 / Wide310x150 (tile): icon đặt giữa, chiếm ~60% chiều cao
  - StoreLogo 50x50, LockScreenLogo 24x24, SplashScreen 620x300
"""

from pathlib import Path
from PIL import Image

HERE = Path(__file__).resolve().parent
SRC = HERE / "FShot-AppIcon-1024.png"
OUT = HERE.parent.parent / "FShot.Packaging" / "Images"

SCALES = [100, 125, 150, 200, 400]
TARGET_SIZES = [16, 20, 24, 30, 32, 36, 40, 48, 60, 64, 72, 80, 96, 256]


def load_trimmed() -> Image.Image:
    img = Image.open(SRC).convert("RGBA")
    bbox = img.getbbox()
    return img.crop(bbox) if bbox else img


def half_up(x: float) -> int:
    """Làm tròn .5 lên (round() của Python làm tròn về số chẵn: 62.5 -> 62, nhưng Store yêu cầu 63)."""
    return int(x + 0.5)


def fit(icon: Image.Image, box: int) -> Image.Image:
    w, h = icon.size
    r = box / max(w, h)
    return icon.resize((max(1, round(w * r)), max(1, round(h * r))), Image.LANCZOS)


def canvas(icon: Image.Image, width: int, height: int, ratio: float) -> Image.Image:
    """Đặt icon vào giữa nền trong suốt width x height, cạnh dài icon = ratio * min(width, height)."""
    out = Image.new("RGBA", (width, height), (0, 0, 0, 0))
    ic = fit(icon, max(1, round(min(width, height) * ratio)))
    out.alpha_composite(ic, ((width - ic.width) // 2, (height - ic.height) // 2))
    return out


def save(img: Image.Image, name: str) -> None:
    img.save(OUT / name)
    print(f"{name:60s} {img.width}x{img.height}")


def main() -> None:
    OUT.mkdir(parents=True, exist_ok=True)
    icon = load_trimmed()

    # (tên, rộng, cao, tỉ lệ icon)
    specs = [
        ("Square44x44Logo", 44, 44, 0.92),
        ("SmallTile", 71, 71, 0.60),
        ("Square150x150Logo", 150, 150, 0.60),
        ("LargeTile", 310, 310, 0.55),
        ("Wide310x150Logo", 310, 150, 0.60),
        ("StoreLogo", 50, 50, 0.96),
        ("LockScreenLogo", 24, 24, 0.96),
        ("SplashScreen", 620, 300, 0.50),
    ]
    for name, w, h, ratio in specs:
        for s in SCALES:
            save(canvas(icon, half_up(w * s / 100), half_up(h * s / 100), ratio), f"{name}.scale-{s}.png")

    # Icon taskbar / Start / File Explorer: không có "plate" nền.
    for t in TARGET_SIZES:
        img = canvas(icon, t, t, 0.92 if t >= 32 else 1.0)
        save(img, f"Square44x44Logo.targetsize-{t}.png")
        save(img, f"Square44x44Logo.targetsize-{t}_altform-unplated.png")
        save(img, f"Square44x44Logo.targetsize-{t}_altform-lightunplated.png")

    # File gốc không scale cũ (StoreLogo.png) bị trùng tên tài nguyên với StoreLogo.scale-*.png -> xóa nếu còn.
    legacy = OUT / "StoreLogo.png"
    if legacy.exists():
        try:
            legacy.unlink()
            print("removed StoreLogo.png (đã thay bằng StoreLogo.scale-*.png)")
        except OSError as e:
            print(f"KHÔNG xóa được StoreLogo.png ({e}); hãy xóa tay để tránh trùng tài nguyên")


if __name__ == "__main__":
    main()
