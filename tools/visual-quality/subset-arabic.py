"""Rebuild the bundled Arabic font (pip install fonttools brotli).

Input: the upstream NotoSansArabic[wdth,wght].ttf; see fonts/README.md.
Keep normal width, real weights 400–800, and Arabic shaping/mark tables.
"""
import sys
from pathlib import Path
from fontTools import subset
from fontTools.ttLib import TTFont
from fontTools.varLib.instancer import instantiateVariableFont
from io import BytesIO

font = instantiateVariableFont(TTFont(sys.argv[1]), {"wdth": 100, "wght": (400, 800)}, inplace=True)
# Round-trip the instanced font before subsetting its lazy gvar table.
buffer = BytesIO()
font.save(buffer)
buffer.seek(0)
font = TTFont(buffer)
subsetter = subset.Subsetter(options=subset.Options())
subsetter.populate(unicodes=[
    *range(0x600, 0x700), *range(0x750, 0x780), *range(0x870, 0x900),
    *range(0xFB50, 0xFE00), *range(0xFE70, 0xFF00), 0x200C, 0x200D,
])
subsetter.subset(font)
font.flavor = "woff2"
destination = Path(__file__).resolve().parents[2] / "CHIFA.Mobile/wwwroot/fonts/noto-sans-arabic.woff2"
font.save(destination)
print(f"{destination}: {destination.stat().st_size:,} bytes")
