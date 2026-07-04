"""轉換後的驗證不變式。

s2twp 會套用台灣詞彙片語規則(如 加载→載入、程序→程式),因此**並非冪等**:
對已轉換文字再跑一次可能又改變。故殘留簡體不能用「再轉換是否為固定點」判定,
改以「可重現性」為核心:現行檔案內容必須等於「原始內容經相同保護 s2twp 轉換」的
結果。此檢查免疫於冪等性問題,並確認保護正確套用、無事後竄改。
"""
import json
import hashlib
import subprocess
from pathlib import Path
import opencc
from encoding import read_file, BOM
from hanutil import strip_han, han_stripped_sha256
from convert import convert_text

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "Plain Craft Launcher 2"
# 轉換前原始碼所在的固定 git 參照(標籤);不可用 HEAD,否則提交轉換後 HEAD 會位移。
BASELINE_REF = "s2t-baseline"

def han_stripped_matches(before: str, after: str) -> bool:
    return strip_han(before) == strip_han(after)

def git_original_text(rel: str) -> str:
    """取得該檔在轉換前基線標籤的原始內容(去除 BOM)。"""
    raw = subprocess.run(["git", "show", f"{BASELINE_REF}:{rel}"], cwd=str(ROOT),
                         capture_output=True).stdout
    if raw.startswith(BOM):
        raw = raw[len(BOM):]
    return raw.decode("utf-8")

def expected_conversion(original_text: str, converter, protected) -> str:
    """原始內容經相同保護與 s2twp 單次轉換後應得的預期結果。"""
    prot = [protected] if isinstance(protected, str) else list(protected)
    return convert_text(original_text, converter, prot)

def current_target_files():
    # 排除建置產物目錄(obj/、bin/):其中的 *.g.vb 等為 WPF 自動產生的中繼檔,非原始碼。
    files = set()
    for ext in ("*.vb", "*.xaml"):
        for path in SRC.rglob(ext):
            parts = set(path.relative_to(SRC).parts)
            if "obj" in parts or "bin" in parts:
                continue
            files.add(path.relative_to(ROOT).as_posix())
    return files

def verify_all():
    baseline = json.loads((Path(__file__).parent / "baseline.json").read_text(encoding="utf-8"))
    prot = json.loads((Path(__file__).parent / "protection.json").read_text(encoding="utf-8"))
    whole = set(prot.get("whole_file", []))
    literals = prot.get("literals", {})
    cc = opencc.OpenCC("s2twp")

    errors = []

    # 完整性:目前檔案集合須與基線一致(無新增/刪除)
    current = current_target_files()
    baseline_keys = set(baseline.keys())
    for rel in sorted(baseline_keys - current):
        errors.append(f"{rel}: 基線檔案已消失")
    for rel in sorted(current - baseline_keys):
        errors.append(f"{rel}: 出現不在基線中的新檔案")

    for rel, meta in baseline.items():
        if rel not in current:
            continue  # 已於上方回報
        path = ROOT / rel
        raw = path.read_bytes()
        # 整檔保護:必須逐位元組與基線相同
        if rel in whole:
            if hashlib.sha256(raw).hexdigest() != meta["full_sha256"]:
                errors.append(f"{rel}: 整檔保護檔遭更動(位元組不符)")
            continue
        text, bom, newline = read_file(path)
        # (d) 編碼保留
        if bom != meta["bom"]:
            errors.append(f"{rel}: BOM 改變")
        if ("crlf" if newline == "\r\n" else "lf") != meta["newline"]:
            errors.append(f"{rel}: 換行改變")
        # (a) 漢字剝除不變式:僅中文改變,程式碼零更動
        if han_stripped_sha256(text) != meta["han_stripped_sha256"]:
            errors.append(f"{rel}: 非中文內容被更動(CJK-strip 不符)")
        # (c) 可重現性:現行內容 == 原始內容經相同保護 s2twp 轉換的結果
        quoted = ['"' + l + '"' for l in literals.get(rel, [])]
        expected = expected_conversion(git_original_text(rel), cc, quoted)
        if text != expected:
            errors.append(f"{rel}: 轉換結果與預期不符(非確定性或遭竄改)")

    if errors:
        print(f"FAIL: {len(errors)} 項問題")
        for e in errors:
            print("  -", e)
        raise SystemExit(1)
    print(f"OK: {len(baseline)} 檔全部通過驗證")

if __name__ == "__main__":
    verify_all()
