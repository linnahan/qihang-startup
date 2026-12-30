# -*- coding: utf-8 -*-
"""Build the self-contained user guide (embedded PNG screenshots)."""
import base64
import io
import sys
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parent
TEMPLATE = ROOT / "pack" / "guide.template.html"
OUT = Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT / "pack" / "使用说明.html"
IMG_DIR = Path(sys.argv[2]) if len(sys.argv) > 2 else ROOT / "test" / "ui-final"


def data_uri(raw, mime="image/png"):
    return "data:%s;base64,%s" % (mime, base64.b64encode(raw).decode("ascii"))


def icon_uri():
    src = ROOT / "assets" / "app-icon-256.png"
    im = Image.open(src).convert("RGBA")
    im = im.resize((160, 160), Image.LANCZOS)
    buf = io.BytesIO()
    im.save(buf, format="PNG", optimize=True)
    return data_uri(buf.getvalue())


def shot_uri(name, fallback):
    for candidate in (IMG_DIR / name, IMG_DIR / fallback, ROOT / "test" / "ui-final" / fallback):
        if candidate.exists():
            raw = candidate.read_bytes()
            print("embed %-26s %8d B  <- %s" % (name, len(raw), candidate))
            return data_uri(raw)
    raise SystemExit("missing screenshot: %s" % name)


html = TEMPLATE.read_text(encoding="utf-8")
repl = {
    "{{IMG_ICON}}": icon_uri(),
    "{{IMG_OVERVIEW}}": shot_uri("final-overview.png", "01-overview-light.png"),
    "{{IMG_DETAIL}}": shot_uri("final-detail.png", "04-detail-drawer.png"),
    "{{IMG_CONFIRM}}": shot_uri("final-confirm.png", "07-confirm-cancel.png"),
}
for key, value in repl.items():
    if key not in html:
        raise SystemExit("placeholder missing: " + key)
    html = html.replace(key, value)

OUT.parent.mkdir(parents=True, exist_ok=True)
OUT.write_text(html, encoding="utf-8")
print("wrote %s  %d B" % (OUT, OUT.stat().st_size))
