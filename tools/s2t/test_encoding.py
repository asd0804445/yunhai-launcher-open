from pathlib import Path
from encoding import read_file, write_file

def test_read_detects_bom_and_crlf(tmp_path):
    p = tmp_path / "a.vb"
    p.write_bytes(b"\xef\xbb\xbf" + "第一行\r\n第二行\r\n".encode("utf-8"))
    text, bom, newline = read_file(p)
    assert bom is True
    assert newline == "\r\n"
    assert text == "第一行\r\n第二行\r\n"

def test_write_roundtrip_preserves_bytes(tmp_path):
    p = tmp_path / "a.vb"
    original = b"\xef\xbb\xbf" + "第一行\r\n".encode("utf-8")
    p.write_bytes(original)
    text, bom, newline = read_file(p)
    write_file(p, text, bom, newline)
    assert p.read_bytes() == original

def test_write_without_bom_lf(tmp_path):
    p = tmp_path / "b.vb"
    p.write_bytes("x\ny\n".encode("utf-8"))
    text, bom, newline = read_file(p)
    assert bom is False and newline == "\n"
    write_file(p, text, bom, newline)
    assert p.read_bytes() == "x\ny\n".encode("utf-8")

def test_write_preserves_mixed_line_endings(tmp_path):
    # 混合換行(多數 CRLF + 一個孤立 LF)必須逐位元組保留,不得被正規化
    p = tmp_path / "m.vb"
    original = b"\xef\xbb\xbf" + "甲\r\n乙\n丙\r\n".encode("utf-8")
    p.write_bytes(original)
    text, bom, newline = read_file(p)
    write_file(p, text, bom, newline)
    assert p.read_bytes() == original
