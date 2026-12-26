"""
Converts the generated UniShell icon image into a transparent rounded PNG (512x512)
and multi-resolution Windows ICO (16, 24, 32, 48, 64, 128, 256) for UniShell.App,
unino.exe, and the Inno Setup Windows installers.

Usage:
    uv run --with pillow python tools/build_unishell_icon.py
"""

from pathlib import Path
from PIL import Image, ImageDraw

SRC = Path(r"C:\Users\agent\.gemini\antigravity\brain\47da3d32-54bf-4679-b2c9-725ac123f266\unishell_icon_1798257401733.jpg")
OUT_PNG = Path("src/UniShell.App/Assets/UniShell.png")
OUT_ICO = Path("src/UniShell.App/Assets/UniShell.ico")


def main() -> None:
    if not SRC.exists():
        raise FileNotFoundError(f"Source icon image not found: {SRC}")

    OUT_PNG.parent.mkdir(parents=True, exist_ok=True)

    img = Image.open(SRC).convert("RGBA")
    w, h = img.size

    # Crop tightly around the centered squircle (~13.5% margin on each edge)
    pad_x = int(w * 0.135)
    pad_y = int(h * 0.135)
    cropped = img.crop((pad_x, pad_y, w - pad_x, h - pad_y)).resize((512, 512), Image.Resampling.LANCZOS)

    # Create antialiased 4x supersampled rounded-square alpha mask for crisp transparent corners
    scale = 4
    mask_big = Image.new("L", (512 * scale, 512 * scale), 0)
    draw = ImageDraw.Draw(mask_big)
    radius = int(512 * scale * 0.235)
    draw.rounded_rectangle([0, 0, 512 * scale - 1, 512 * scale - 1], radius=radius, fill=255)
    mask = mask_big.resize((512, 512), Image.Resampling.LANCZOS)

    cropped.putalpha(mask)

    # Place onto a 512x512 transparent canvas with slight breathing room (~3%)
    canvas = Image.new("RGBA", (512, 512), (0, 0, 0, 0))
    inner = cropped.resize((480, 480), Image.Resampling.LANCZOS)
    canvas.paste(inner, (16, 16), inner)

    canvas.save(OUT_PNG, format="PNG")
    canvas.save(
        OUT_ICO,
        format="ICO",
        sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)],
    )

    print(f"Created {OUT_PNG} ({OUT_PNG.stat().st_size:,} bytes)")
    print(f"Created {OUT_ICO} ({OUT_ICO.stat().st_size:,} bytes)")


if __name__ == "__main__":
    main()
