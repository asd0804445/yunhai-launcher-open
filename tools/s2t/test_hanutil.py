from hanutil import strip_han, han_stripped_sha256

def test_strip_han_removes_only_han():
    assert strip_han('If Type = "指南" Then') == 'If Type = "" Then'

def test_strip_han_keeps_ascii_and_punct():
    assert strip_han("a=1; '註解。") == "a=1; '。"

def test_hash_stable_regardless_of_han_change():
    a = han_stripped_sha256('x = "软件"')
    b = han_stripped_sha256('x = "軟體"')
    assert a == b
