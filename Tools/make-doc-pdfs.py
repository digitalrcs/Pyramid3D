"""Print the two tracked Markdown guides with Edge in isolated, temporary profiles."""
from pathlib import Path
from tempfile import TemporaryDirectory
import os
import re
import subprocess

import markdown

ROOT = Path(__file__).resolve().parent.parent
DOCS = ROOT / "docs"
VERSION = (ROOT / "VERSION").read_text(encoding="utf-8").strip()
EDGE = Path(os.environ.get("ProgramFiles(x86)", r"C:\Program Files (x86)")) / "Microsoft/Edge/Application/msedge.exe"

STYLE = """
@page {
  size: A4;
  margin: 17mm 16mm 16mm;
  @top-left {content: "PYRAMID 3D    /    GUIDE";font: bold 8pt 'Segoe UI';color:#806338;letter-spacing:.12em}
  @top-right {content: "WINDOWS     ·     VERSION"; font:8pt 'Segoe UI';color:#806338}
  @bottom-left {content: "© 2026 DigitalRCS";font:8pt 'Segoe UI';color:#806338}
  @bottom-right {content:counter(page) "   /   " counter(pages);font:8pt 'Segoe UI';color:#806338}
}
* {box-sizing:border-box}
body {margin:0; font:10.2pt/1.322 'Segoe UI',Arial,sans-serif; color:#242421;
      -webkit-print-color-adjust:exact; print-color-adjust:exact}
header {height:44mm; position:relative; overflow:hidden; border-bottom:2pt solid #bc863b}
header img {width:100%; height:100%; object-fit:contain; object-position:right; background:#112423}
header aside {position:absolute; inset:0; padding:10mm 7mm;
      background:linear-gradient(to right,#112423 49%,rgba(17,36,35,.8) 57%,transparent 72%)}
header b {font: bold 8pt 'Segoe UI'; letter-spacing:.33em; color:#ecc37d}
header h1 {color:#fffbef; font:24pt Georgia,serif; margin:2mm 0}
h2,h3,h4 {break-after:avoid;line-height:1.2}
h2 {font: bold 15.5pt Georgia,serif; color:#224d50; border-bottom:.7pt solid #ae873e; padding-bottom:4pt; margin:13pt 0 6pt}
h3 {font:bold 12pt Georgia,serif; color:#7a4815; margin:12pt 0 4pt}
h4 {margin:8pt 0 4pt}
p,ul,ol {margin:5pt 0;orphans:2;widows:2}
ul,ol {padding-left:18pt}
li {margin:2pt 0}
li::marker {color:#95530e; font-weight:bold}
strong {font-weight:650}
h2:has(+ figure) {break-before:page; margin-top:0}
figure {break-inside:avoid; margin:6pt 0 8pt}
figure img {width:100%; display:block}
figcaption {color:#304442; font-size:9pt; margin:4pt 0}
p:has(+ table) {break-after:avoid}
hr {border:0; margin:0}
blockquote {margin:7pt 0; border-left:2.3pt solid #b98132; background:#faf3df; padding:4pt 8pt}
blockquote p {margin:2pt 0}
table {border-collapse:collapse; width:100%;font-size:9.3pt;line-height:1.33;margin:6pt 0 10pt}
th {background:#184947;color:white;text-align:left;font-weight:600}
th,td {padding:2.38pt 5.5pt;vertical-align:top;border:.45pt solid #c5ccc2}
/* Keep short reference tables intact and repeat headers on longer ones. */
table:not(:has(tbody tr:nth-child(8))) {break-inside:avoid}
thead {display:table-header-group}
tr {break-inside:avoid}
tbody tr:first-child {break-after:avoid}
tbody tr:last-child {break-before:avoid}
h2:last-of-type:has(+ ul) + ul {break-inside:avoid}
tr:nth-child(even) td {background:#f1f5f0}
td:first-child {color:#173f3e; min-width:27mm}
code {font:9pt Consolas,monospace;background:#f1ece2;overflow-wrap:anywhere}
pre {background:#f1ece2; padding:6pt 8pt; white-space:pre-wrap}
a {color: #805010}
"""


def make(name, title):
    source = (DOCS / (name + ".md")).read_text(encoding="utf-8")
    if "Windows " + VERSION not in source.splitlines()[2]:
        raise ValueError("Update " + name + ".md for Windows " + VERSION)
    body = markdown.markdown(source, extensions=["tables", "fenced_code", "sane_lists"])
    body = re.sub(r"^<h1>.+?</h1>", "", body, count=1)
    style = STYLE.replace("GUIDE", title.upper()).replace("VERSION", VERSION)
    image = (ROOT / "Assets/Resources/Menu/Threshold.png").as_uri()
    page = f"""<!doctype html><html lang="en"><head><meta charset="utf-8">
        <base href="{DOCS.as_uri()}/">
        <title>Pyramid 3D | {title} | {VERSION}</title><style>{style}</style></head>
        <body><header><img src="{image}" alt=""><aside><b>PYRAMID 3D</b>
        <h1>{title}</h1></aside></header>{body}</body></html>"""
    output = DOCS / f"Pyramid3D-{name}.pdf"
    with TemporaryDirectory(prefix="Pyramid-guide-", ignore_cleanup_errors=True) as tmp:
        folder = Path(tmp)
        html, pdf = folder / "guide.html", folder / "guide.pdf"
        html.write_text(page, encoding="utf-8")
        subprocess.run([str(EDGE), "--headless", "--disable-gpu", "--no-pdf-header-footer",
                        "--no-first-run", "--user-data-dir=" + str(folder / "profile"),
                        "--print-to-pdf=" + str(pdf), html.as_uri()], check=True, timeout=120)
        data = pdf.read_bytes()
        if not data.startswith(b"%PDF-") or b"%%EOF" not in data[-64:]:
            raise RuntimeError("Edge returned an incomplete document")
        output.write_bytes(data)
        print("Wrote", output)


if __name__ == "__main__":
    make("PlayerGuide", "Player Guide")
    make("SecretsAndCheats", "Secrets and Cheats")
