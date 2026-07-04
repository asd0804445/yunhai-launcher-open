import opencc

def test_s2twp_localizes_vocabulary():
    cc = opencc.OpenCC("s2twp")
    assert cc.convert("默认软件的视频内存") == "預設軟體的影片記憶體"

def test_s2t_is_char_idempotent_on_traditional():
    cc = opencc.OpenCC("s2t")
    assert cc.convert("繁") == "繁"
