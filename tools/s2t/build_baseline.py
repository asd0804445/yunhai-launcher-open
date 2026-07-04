"""產生轉換前的基線 manifest(漢字剝除雜湊 + BOM/換行旗標)。"""
import json
import hashlib
from pathlib import Path
from encoding import read_file
from hanutil import han_stripped_sha256

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "Plain Craft Launcher 2"

def target_files():
    for ext in ("*.vb", "*.xaml"):
        yield from SRC.rglob(ext)

def build():
    manifest = {}
    for path in sorted(target_files()):
        raw = path.read_bytes()
        text, bom, newline = read_file(path)
        rel = path.relative_to(ROOT).as_posix()
        manifest[rel] = {
            "han_stripped_sha256": han_stripped_sha256(text),
            "full_sha256": hashlib.sha256(raw).hexdigest(),
            "bom": bom,
            "newline": "crlf" if newline == "\r\n" else "lf",
        }
    out = Path(__file__).parent / "baseline.json"
    out.write_text(json.dumps(manifest, ensure_ascii=False, indent=2), encoding="utf-8")
    print(f"baseline: {len(manifest)} files -> {out}")

if __name__ == "__main__":
    build()
