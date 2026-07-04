"""掃描可能屬於「功能性」而不該轉換的中文字串候選。"""
import re
import json
from pathlib import Path

HAN = "㐀-䶿一-鿿豈-﫿"
STR = r'"([^"\r\n]*[' + HAN + r'][^"\r\n]*)"'

# 每個 pattern 擷取 group(1) 為候選字串。
# VB 的 "=" 同時是指派與比較,故只在條件關鍵字情境下才視為比較,
# 避免把一般 UI 指派(如 .Text = "帮助")誤列為功能字串。
PATTERNS = [
    re.compile(r'\b(?:If|ElseIf|AndAlso|OrElse)\b.*?(?:=|<>)\s*' + STR),  # 條件式比較
    re.compile(r'\bCase\s+' + STR),            # Select Case
    re.compile(r'\.(?:Contains|StartsWith|EndsWith)\(\s*' + STR),
    re.compile(r'x:Key\s*=\s*' + STR),         # XAML 資源鍵
    re.compile(r'SuppressMessage\(\s*' + STR), # IDE 中繼資料
    re.compile(r'Regex\(\s*' + STR),           # Regex 字面值
    re.compile(r'https?://\S*[' + HAN + r']\S*'),  # URL 內中文
]

def find_candidates(line: str):
    out = []
    for pat in PATTERNS:
        for m in pat.finditer(line):
            lit = m.group(1) if m.groups() else m.group(0)
            out.append({"literal": lit, "pattern": pat.pattern})
    return out

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "Plain Craft Launcher 2"

def scan_all():
    results = []
    for ext in ("*.vb", "*.xaml"):
        for path in sorted(SRC.rglob(ext)):
            rel = path.relative_to(ROOT).as_posix()
            for n, line in enumerate(path.read_text(encoding="utf-8-sig").splitlines(), 1):
                for c in find_candidates(line):
                    results.append({"file": rel, "line": n,
                                    "literal": c["literal"], "context": line.strip()})
    out = Path(__file__).parent / "candidates.jsonl"
    with out.open("w", encoding="utf-8") as f:
        for r in results:
            f.write(json.dumps(r, ensure_ascii=False) + "\n")
    print(f"candidates: {len(results)} -> {out}")
    return results

if __name__ == "__main__":
    scan_all()
