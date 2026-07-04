import opencc
from verify import han_stripped_matches, expected_conversion

CC = opencc.OpenCC("s2twp")

def test_han_stripped_matches():
    assert han_stripped_matches('x = "软件"', 'x = "軟體"') is True
    assert han_stripped_matches('x = "软件"', 'y = "軟體"') is False

def test_expected_conversion_converts():
    assert expected_conversion("默认软件", CC, "") == "預設軟體"

def test_expected_conversion_respects_protection():
    # 引號包裹的保護字面值保持簡體,其餘照常轉換
    assert expected_conversion('x = "国内"', CC, '"国内"') == 'x = "国内"'

def test_expected_conversion_variant_chars_stable():
    # 台灣正體異體字(群/秘/吃/床/峰)單次 s2twp 轉換保持不變
    assert expected_conversion("群秘吃床峰", CC, "") == "群秘吃床峰"
