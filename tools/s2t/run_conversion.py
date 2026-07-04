"""對全部目標檔執行 s2twp 轉換(遵守 protection.json)。"""
import json
from pathlib import Path
import opencc
from encoding import read_file, write_file
from convert import convert_text

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "Plain Craft Launcher 2"

def target_files():
    for ext in ("*.vb", "*.xaml"):
        yield from sorted(SRC.rglob(ext))

def main(only=None):
    cc = opencc.OpenCC("s2twp")
    prot = json.loads((Path(__file__).parent / "protection.json").read_text(encoding="utf-8"))
    whole = set(prot.get("whole_file", []))
    literals = prot.get("literals", {})
    converted = skipped = 0
    for path in target_files():
        rel = path.relative_to(ROOT).as_posix()
        if only and rel not in only:
            continue
        if rel in whole:
            skipped += 1
            continue
        text, bom, newline = read_file(path)
        # 保護字串以「引號包裹的完整字串字面值」比對:遮罩 "启动" 而非裸字 启动,
        # 只凍結該功能性字面值,不會凍結 "启动游戏" 等較長顯示字串中的同一片段。
        quoted = ['"' + l + '"' for l in literals.get(rel, [])]
        new = convert_text(text, cc, quoted)
        if new != text:
            write_file(path, new, bom, newline)
            converted += 1
    print(f"converted={converted} skipped_whole_file={skipped}")

if __name__ == "__main__":
    main()
