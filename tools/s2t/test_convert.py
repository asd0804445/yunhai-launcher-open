import pytest
import opencc
from convert import convert_text

CC = opencc.OpenCC("s2twp")

def test_converts_plain_text():
    assert convert_text("默认软件", CC, []) == "預設軟體"

def test_protected_literal_kept_verbatim():
    src = 'If Type = "指南" Then 显示帮助'
    out = convert_text(src, CC, ["指南"])
    assert '"指南"' in out           # 保護字串保持簡體
    assert "顯示說明" in out or "顯示" in out  # 其餘照常轉換

def test_protection_does_not_leak_token():
    out = convert_text("软件指南软件", CC, ["指南"])
    assert "\x01" not in out
    assert out == "軟體指南軟體"

def test_longer_protected_masked_first():
    # 較長保護字串優先遮罩,避免被短字串部分覆蓋
    out = convert_text("下载指南默认", CC, ["下载指南"])
    assert "下载指南" in out
    assert out.endswith("預設")

def test_deterministic_regardless_of_literal_order():
    a = convert_text("认为了", CC, ["认为", "为了"])
    b = convert_text("认为了", CC, ["为了", "认为"])
    assert a == b

def test_overlapping_literals_do_not_corrupt():
    # 重疊保護字串不得產生半轉換的混合字(如 "認为")
    out = convert_text("认为了", CC, ["认为", "为了"])
    assert out == "认为了"

def test_many_literals_no_token_collision():
    lits = [f"甲{i}乙" for i in range(12)]  # 甲0乙 .. 甲11乙
    text = "默认" + "".join(lits) + "软件"
    out = convert_text(text, CC, lits)
    assert "\x01" not in out
    for lit in lits:
        assert lit in out
    assert out.startswith("預設") and out.endswith("軟體")

def test_sentinel_in_text_raises():
    with pytest.raises(ValueError):
        convert_text("a\x01b", CC, [])
