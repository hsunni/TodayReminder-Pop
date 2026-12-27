"""把字型裡的數字轉成 WPF 路徑，輸出 src/Digits.cs。用法：python3 digits.py 字型.ttf ../src/Digits.cs"""
import sys
from fontTools.ttLib import TTFont
from fontTools.pens.svgPathPen import SVGPathPen
from fontTools.pens.transformPen import TransformPen
f = TTFont(sys.argv[1]); g = f.getGlyphSet(); cmap = f.getBestCmap(); k = 1000 / f["head"].unitsPerEm
rows = []
for ch in "0123456789:/":
    p = SVGPathPen(g, ntos=lambda v: format(round(v, 1), "g")); g[cmap[ord(ch)]].draw(TransformPen(p, (k, 0, 0, -k, 0, 0)))
    rows.append('            { \'%s\', new Glyph(%s, "F1 %s") },' % (ch, format(round(g[cmap[ord(ch)]].width * k, 1), "g"), p.getCommands()))
open(sys.argv[2], "w", encoding="utf-8").write('''// 由 tools/digits.py 產生，不要手改。
// 外框取自 Barlow Condensed SemiBold，Copyright 2017 The Barlow Project Authors，SIL Open Font License 1.1，全文見 fonts/OFL.txt。
using System.Collections.Generic;

namespace TodayReminder
{
    static class Digits
    {
        public const double CapHeight = %s;
        /// <summary>基線在 y = 0，每個字以 1000 為一個字級。</summary>
        public static readonly Dictionary<char, Glyph> Map = new Dictionary<char, Glyph>
        {
%s
        };
    }
}
''' % (format(f["OS/2"].sCapHeight * k, "g"), "\n".join(rows)))
