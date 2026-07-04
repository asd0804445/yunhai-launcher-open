from scanner import find_candidates

def test_finds_equality_comparison():
    line = 'If Type = "指南" Then'
    cands = find_candidates(line)
    assert "指南" in [c["literal"] for c in cands]

def test_finds_case_and_contains():
    assert find_candidates('Case "教程"')[0]["literal"] == "教程"
    assert find_candidates('.Contains("正版")')[0]["literal"] == "正版"

def test_finds_xkey():
    assert find_candidates('<Style x:Key="标题样式">')[0]["literal"] == "标题样式"

def test_ignores_plain_assignment_ui_string():
    # 一般 UI 指派不是功能字串候選
    assert find_candidates('.Text = "帮助"') == []

def test_ignores_ascii_only():
    assert find_candidates('If x = "ok" Then') == []
