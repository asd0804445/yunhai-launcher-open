from pathlib import Path

BOM = b"\xef\xbb\xbf"

def read_file(path: Path):
    raw = Path(path).read_bytes()
    bom = raw.startswith(BOM)
    if bom:
        raw = raw[len(BOM):]
    text = raw.decode("utf-8")
    newline = "\r\n" if "\r\n" in text else "\n"
    return text, bom, newline

def write_file(path: Path, text: str, bom: bool, newline: str):
    # 不正規化換行:read→convert 已逐位元組保留原換行(OpenCC 不動 \r\n / \n),
    # 直接寫回可確保「僅中文改變」,並正確保留混合換行的檔案(如 PageOtherAbout.xaml)。
    # newline 參數保留以維持介面相容,不再使用。
    data = text.encode("utf-8")
    if bom:
        data = BOM + data
    path = Path(path)
    tmp = path.with_name(path.name + ".s2ttmp")
    tmp.write_bytes(data)
    tmp.replace(path)  # 原子替換
