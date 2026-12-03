# make-doc-pdfs.py
# Turns the player documents in docs/ (Markdown) into the PDFs the installer ships:
#   docs/PlayerGuide.md       -> docs/Pyramid3D-PlayerGuide.pdf
#   docs/SecretsAndCheats.md  -> docs/Pyramid3D-SecretsAndCheats.pdf
# Each Markdown file becomes a styled web page, which Microsoft Edge (already on every
# Windows PC) prints to PDF without opening a window.
#
# Needs: python -m pip install markdown
# Run from the Game3D folder:  python Tools/make-doc-pdfs.py

import os
import subprocess
import tempfile
import time

import markdown

HERE = os.path.dirname(os.path.abspath(__file__))
DOCS = os.path.join(HERE, "..", "docs")
EDGE = r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"
VERSION = open(os.path.join(HERE, "..", "VERSION"), encoding="utf-8").read().strip()

STYLE = """
@page { size: A4; margin: 18mm 16mm; }
body { font-family: Georgia, 'Times New Roman', serif; color: #2b2116; font-size: 10.5pt; line-height: 1.45; }
h1 { font-size: 24pt; color: #7a4a12; border-bottom: 3px double #b8862f; padding-bottom: 4px; margin-top: 0; }
h2 { font-size: 15pt; color: #7a4a12; border-bottom: 1px solid #d9c39a; margin-top: 18pt; page-break-after: avoid; }
h3 { font-size: 12pt; color: #5a3610; page-break-after: avoid; }
table { border-collapse: collapse; width: 100%; margin: 6pt 0 10pt; font-size: 9.5pt; page-break-inside: avoid; }
th { background: #efe2c4; text-align: left; }
th, td { border: 1px solid #d2bd92; padding: 3px 6px; vertical-align: top; }
tr:nth-child(even) td { background: #faf5ea; }
code { font-family: Consolas, monospace; background: #f3ead6; padding: 0 3px; border-radius: 2px; font-size: 9pt; }
pre { background: #f3ead6; padding: 6px 8px; border-radius: 3px; white-space: pre-wrap; }
a { color: #7a4a12; }
.footer { margin-top: 20pt; font-size: 8.5pt; color: #8a7a60; border-top: 1px solid #d9c39a; padding-top: 4pt; }
"""


def make(name, pdf_name):
    with open(os.path.join(DOCS, name), encoding="utf-8") as f:
        body = markdown.markdown(f.read(), extensions=["tables", "fenced_code", "sane_lists"])
    page = ("<!DOCTYPE html><html><head><meta charset='utf-8'><title>Pyramid 3D</title><style>" + STYLE
            + "</style></head><body>" + body + "<div class='footer'>Pyramid 3D " + VERSION + " &middot; DigitalRCS</div></body></html>")
    html = os.path.join(tempfile.gettempdir(), "pyramid-doc-" + name + ".html")
    with open(html, "w", encoding="utf-8") as f:
        f.write(page)
    pdf = os.path.abspath(os.path.join(DOCS, pdf_name))
    profile = os.path.join(tempfile.gettempdir(), "pyramid-doc-edge")     # Its own profile, so an open Edge does not interfere.
    before = os.path.getmtime(pdf) if os.path.exists(pdf) else 0
    for attempt in range(3):      # Edge sometimes hands the job to a copy still closing, and nothing is written.
        subprocess.run([EDGE, "--headless", "--disable-gpu", "--no-pdf-header-footer", "--user-data-dir=" + profile,
                        "--print-to-pdf=" + pdf, "file:///" + html.replace("\\", "/")], check=True)
        for wait in range(20):
            if os.path.exists(pdf) and os.path.getmtime(pdf) != before:
                print("wrote", pdf)
                return
            time.sleep(0.5)
    print("NOT written:", pdf)


if __name__ == "__main__":
    make("PlayerGuide.md", "Pyramid3D-PlayerGuide.pdf")
    make("SecretsAndCheats.md", "Pyramid3D-SecretsAndCheats.pdf")
