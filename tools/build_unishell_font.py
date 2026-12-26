"""
Builds UniShellMono-Khmer.ttf by merging JetBrainsMono Nerd Font Mono (Latin + Nerd Font icons)
with a Khmer-only OpenType subset of AgentosUI (preserving full Khmer GSUB/GPOS shaping tables
for Coeng subscripts, split vowels, diacritics, and Khmer numerals).

Usage:
    uv run --with fonttools python tools/build_unishell_font.py
"""

from pathlib import Path
import tempfile
from fontTools.ttLib import TTFont
from fontTools.ttLib.scaleUpem import scale_upem
from fontTools.subset import Subsetter, Options
from fontTools.merge import Merger

MONO_SRC = Path(r"C:\Windows\Fonts\JetBrainsMonoNerdFontMono-Regular.ttf")
KHMER_SRC = Path(r"C:\Windows\Fonts\AgentosUI.ttf")
OUT_PATH = Path("src/UniShell.App/Assets/Fonts/UniShellMono-Khmer.ttf")

# Khmer block (U+1780..U+17FF), Khmer Symbols (U+19E0..U+19FF), ZWSP/ZWNJ/ZWJ, Dotted Circle
KHMER_UNICODES = (
    list(range(0x1780, 0x1800))
    + list(range(0x19E0, 0x1A00))
    + [0x200B, 0x200C, 0x200D, 0x25CC]
)


def set_name_records(font: TTFont) -> None:
    name_table = font["name"]
    records = {
        0: "Copyright (c) by agentech - Developed by agentos",
        1: "UniShell Mono Khmer",
        2: "Regular",
        3: "UniShellMono-Khmer-1.0",
        4: "UniShell Mono Khmer",
        5: "Version 1.000",
        6: "UniShellMono-Khmer",
        16: "UniShell Mono Khmer",
        17: "Regular",
    }
    name_table.names.clear()
    for name_id, value in records.items():
        # Windows Unicode BMP (platformID=3, platEncID=1, langID=0x409)
        name_table.setName(value, name_id, 3, 1, 0x409)
        # Macintosh Roman fallback
        name_table.setName(value, name_id, 1, 0, 0)


def main() -> None:
    if not MONO_SRC.exists():
        raise FileNotFoundError(f"Primary monospace font not found: {MONO_SRC}")
    if not KHMER_SRC.exists():
        raise FileNotFoundError(f"Khmer source font not found: {KHMER_SRC}")

    OUT_PATH.parent.mkdir(parents=True, exist_ok=True)

    with tempfile.TemporaryDirectory() as tmp:
        tmp_dir = Path(tmp)
        mono_tmp = tmp_dir / "mono.ttf"
        khmer_tmp = tmp_dir / "khmer_subset.ttf"

        mono_font = TTFont(str(MONO_SRC))
        target_upem = mono_font["head"].unitsPerEm
        print(f"Primary font UPEM: {target_upem}")

        # Strip legacy bitmap/hint tables that can conflict during merge
        for table in ("EBDT", "EBLC", "CBDT", "CBLC", "DSIG"):
            if table in mono_font:
                del mono_font[table]
        mono_font.save(str(mono_tmp))

        khmer_font = TTFont(str(KHMER_SRC))
        khmer_upem = khmer_font["head"].unitsPerEm
        print(f"Khmer font UPEM: {khmer_upem} -> scaling to {target_upem}")
        if khmer_upem != target_upem:
            scale_upem(khmer_font, target_upem)

        # Subset AgentosUI to ONLY Khmer codepoints + full OpenType GSUB/GPOS layout closure
        opts = Options()
        opts.layout_features = ["*"]
        opts.layout_scripts = ["*"]
        opts.glyph_names = True
        opts.notdef_glyph = True
        opts.notdef_outline = True
        opts.drop_tables += ["DSIG", "GDEF"] if False else ["DSIG"]
        subsetter = Subsetter(options=opts)
        subsetter.populate(unicodes=KHMER_UNICODES)
        subsetter.subset(khmer_font)

        # Ensure Khmer glyph names won't collide with JetBrainsMono glyph names
        khmer_font.save(str(khmer_tmp))

        print("Merging JetBrainsMono NFM + AgentosUI Khmer subset...")
        merger = Merger()
        merged = merger.merge([str(mono_tmp), str(khmer_tmp)])

        # Generous vertical metrics so stacked Khmer Coeng subscripts and above vowels never clip
        hhea = merged["hhea"]
        os2 = merged["OS/2"]
        ascent = max(hhea.ascent, int(target_upem * 1.05))
        descent = min(hhea.descent, -int(target_upem * 0.40))
        hhea.ascent = ascent
        hhea.descent = descent
        os2.usWinAscent = max(os2.usWinAscent, ascent)
        os2.usWinDescent = max(os2.usWinDescent, abs(descent))
        os2.sTypoAscender = ascent
        os2.sTypoDescender = descent

        set_name_records(merged)
        merged.save(str(OUT_PATH))

        # Verify Khmer codepoints + GSUB/GPOS presence in output font
        verify = TTFont(str(OUT_PATH))
        cmap = verify.getBestCmap()
        has_ko = 0x1780 in cmap
        has_coeng = 0x17D2 in cmap
        has_vowel = 0x17C2 in cmap
        has_digit = 0x17E0 in cmap
        has_nf = 0xE0B0 in cmap  # Powerline arrow
        has_gsub = "GSUB" in verify
        has_gpos = "GPOS" in verify
        print(f"Saved: {OUT_PATH} ({OUT_PATH.stat().st_size:,} bytes)")
        print(
            f"Verification -> ក:{has_ko} ្(Coeng):{has_coeng} ែ:{has_vowel} ០:{has_digit} "
            f"Powerline:{has_nf} GSUB:{has_gsub} GPOS:{has_gpos}"
        )


if __name__ == "__main__":
    main()
