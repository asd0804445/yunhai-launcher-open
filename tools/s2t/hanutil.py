import re
import hashlib

# 涵蓋 OpenCC 會操作的漢字範圍:Ext-A、URO、相容表意文字、Ext-B+。
HAN_RE = re.compile(
    "[㐀-䶿一-鿿豈-﫿\U00020000-\U0002ffff]"
)

def strip_han(text: str) -> str:
    return HAN_RE.sub("", text)

def han_stripped_sha256(text: str) -> str:
    return hashlib.sha256(strip_han(text).encode("utf-8")).hexdigest()
