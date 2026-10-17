# -*- coding: utf-8 -*-
"""ساخت docs/handover.html از روی HANDOVER.md.

چرا این اسکریپت هست: پیش‌تر HTML سند انتقال دستی نگه‌داری می‌شد و از خودِ
HANDOVER.md عقب می‌افتاد. حالا HTML و PDF همیشه از یک منبع ساخته می‌شوند.

    python docs/build-handover.py

سپس برای PDF:

    chrome --headless --no-pdf-header-footer \
        --print-to-pdf="docs/سند انتقال GasISO.pdf" "file:///.../docs/handover.html"
"""
import html
import io
import os
import re

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SOURCE = os.path.join(ROOT, "HANDOVER.md")
TARGET = os.path.join(ROOT, "docs", "handover.html")

HEAD = """<!DOCTYPE html><html lang="fa" dir="rtl"><head><meta charset="utf-8">
<title>سند انتقال GasISO</title><style>
@font-face { font-family:'Vazirmatn'; src:url('Vazirmatn-Regular.ttf') format('truetype'); font-weight:400; }
@font-face { font-family:'Vazirmatn'; src:url('Vazirmatn-Bold.ttf') format('truetype'); font-weight:700; }
@page { size:A4; margin:16mm 14mm 18mm 14mm; }
*{box-sizing:border-box}
body{font-family:'Vazirmatn',Tahoma,sans-serif;font-size:10pt;line-height:1.85;color:#1a1a1a;margin:0}
h1{font-size:24pt;color:#006a92;margin:0 0 6pt}
h2{font-size:14pt;color:#006a92;border-bottom:2px solid #00a0d7;padding-bottom:4pt;margin:20pt 0 9pt;page-break-after:avoid}
h3{font-size:11.5pt;color:#144;margin:13pt 0 5pt;page-break-after:avoid}
h4{font-size:10pt;color:#333;margin:9pt 0 4pt;page-break-after:avoid}
p{margin:0 0 6pt;text-align:justify}
ul,ol{margin:0 0 7pt;padding-right:19pt}
li{margin-bottom:3pt}
table{width:100%;border-collapse:collapse;margin:7pt 0 11pt;font-size:9pt}
tr{page-break-inside:avoid}
thead{display:table-header-group}
th,td{border:1px solid #c8d2d8;padding:4pt 6pt;text-align:right;vertical-align:top}
th{background:#eaf5fa;font-weight:700;color:#00506e}
tr:nth-child(even) td{background:#fafcfd}
code{font-family:Consolas,'Vazirmatn',monospace;background:#f2f5f7;padding:1pt 4pt;border-radius:3px;font-size:9pt;unicode-bidi:plaintext;display:inline-block}
pre{background:#f7f9fa;border:1px solid #dde5ea;border-right:3px solid #00a0d7;padding:7pt 10pt;margin:7pt 0 10pt;
    font-family:Consolas,monospace;font-size:9pt;line-height:1.6;direction:ltr;text-align:left;
    white-space:pre-wrap;page-break-inside:avoid}
blockquote{margin:8pt 0;padding:7pt 11pt;background:#fff8e6;border-right:3px solid #e0a800;page-break-inside:avoid}
blockquote p{margin:0 0 4pt}
blockquote p:last-child{margin:0}
hr{border:0;border-top:1px solid #dde5ea;margin:14pt 0}
</style></head><body>
"""

INLINE = (
    (re.compile(r"`([^`]+)`"), lambda m: "<code>%s</code>" % html.escape(m.group(1))),
    (re.compile(r"\*\*([^*]+)\*\*"), r"<strong>\1</strong>"),
    (re.compile(r"(?<!\*)\*([^*\n]+)\*(?!\*)"), r"<em>\1</em>"),
)


def inline(text):
    """کدهای درون‌خطی اول پردازش می‌شوند تا ** داخلشان تفسیر نشود."""
    out, last = [], 0
    for m in INLINE[0][0].finditer(text):
        out.append(_emphasis(html.escape(text[last:m.start()])))
        out.append("<code>%s</code>" % html.escape(m.group(1)))
        last = m.end()
    out.append(_emphasis(html.escape(text[last:])))
    return "".join(out)


def _emphasis(text):
    for pattern, repl in INLINE[1:]:
        text = pattern.sub(repl, text)
    return text


def convert(md):
    lines = md.split("\n")
    out, i = [], 0
    while i < len(lines):
        line = lines[i]

        if line.startswith("```"):
            block, i = [], i + 1
            while i < len(lines) and not lines[i].startswith("```"):
                block.append(lines[i])
                i += 1
            out.append("<pre>%s</pre>" % html.escape("\n".join(block)))
            i += 1
            continue

        if line.startswith("|") and i + 1 < len(lines) and re.match(r"^\|[\s:|-]+\|$", lines[i + 1]):
            head = [c.strip() for c in line.strip("|").split("|")]
            i += 2
            rows = []
            while i < len(lines) and lines[i].startswith("|"):
                rows.append([c.strip() for c in lines[i].strip("|").split("|")])
                i += 1
            cells = "".join("<th>%s</th>" % inline(c) for c in head)
            body = "".join(
                "<tr>%s</tr>" % "".join("<td>%s</td>" % inline(c) for c in r) for r in rows)
            out.append("<table><thead><tr>%s</tr></thead><tbody>%s</tbody></table>" % (cells, body))
            continue

        if line.startswith(">"):
            quote = []
            while i < len(lines) and lines[i].startswith(">"):
                quote.append(lines[i].lstrip(">").strip())
                i += 1
            paragraphs = "\n".join(quote).split("\n\n")
            out.append("<blockquote>%s</blockquote>"
                       % "".join("<p>%s</p>" % inline(p.replace("\n", " ")) for p in paragraphs if p.strip()))
            continue

        m = re.match(r"^(#{1,4})\s+(.*)$", line)
        if m:
            level = len(m.group(1))
            out.append("<h%d>%s</h%d>" % (level, inline(m.group(2)), level))
            i += 1
            continue

        if re.match(r"^\s*[-*]\s+", line) or re.match(r"^\s*\d+\.\s+", line):
            ordered = bool(re.match(r"^\s*\d+\.\s+", line))
            items = []
            while i < len(lines) and (re.match(r"^\s*[-*]\s+", lines[i]) or re.match(r"^\s*\d+\.\s+", lines[i])):
                items.append(re.sub(r"^\s*(?:[-*]|\d+\.)\s+", "", lines[i]))
                i += 1
                # ادامه‌ی چندخطی یک قلم
                while i < len(lines) and lines[i].startswith("   ") and lines[i].strip():
                    items[-1] += " " + lines[i].strip()
                    i += 1
            tag = "ol" if ordered else "ul"
            out.append("<%s>%s</%s>" % (tag, "".join("<li>%s</li>" % inline(x) for x in items), tag))
            continue

        if line.strip() == "---":
            out.append("<hr>")
            i += 1
            continue

        if line.strip():
            para = [line.strip()]
            i += 1
            while i < len(lines) and lines[i].strip() and not re.match(
                    r"^(#{1,4}\s|\||>|```|\s*[-*]\s|\s*\d+\.\s|---$)", lines[i]):
                para.append(lines[i].strip())
                i += 1
            out.append("<p>%s</p>" % inline(" ".join(para)))
            continue

        i += 1
    return "\n".join(out)


md = io.open(SOURCE, encoding="utf-8").read()
io.open(TARGET, "w", encoding="utf-8").write(HEAD + convert(md) + "\n</body></html>")
print("wrote", TARGET, "from", os.path.basename(SOURCE))
