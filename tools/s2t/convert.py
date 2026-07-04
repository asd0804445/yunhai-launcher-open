import re

SENTINEL = "\x01"  # SOH 控制字元:原始碼絕不出現,OpenCC 不會更動。

def convert_text(text: str, converter, protected_literals) -> str:
    """遮罩保護字串 → OpenCC 轉換 → 還原。

    以位置為基礎、非重疊地遮罩保護字串(長者優先),確保結果具決定性,
    且重疊的保護字串不會互相破壞。
    """
    if SENTINEL in text:
        raise ValueError("SENTINEL 控制字元不應出現在原始碼中")
    literals = sorted({p for p in protected_literals if p}, key=lambda p: (-len(p), p))
    for lit in literals:
        if SENTINEL in lit:
            raise ValueError(f"保護字串不應含 SENTINEL: {lit!r}")
    if not literals:
        return converter.convert(text)
    pattern = re.compile("|".join(re.escape(lit) for lit in literals))
    tokens = {}
    counter = 0

    def _mask(m):
        nonlocal counter
        token = f"{SENTINEL}P{counter}{SENTINEL}"
        tokens[token] = m.group(0)
        counter += 1
        return token

    masked = pattern.sub(_mask, text)
    converted = converter.convert(masked)
    for token, lit in tokens.items():
        converted = converted.replace(token, lit)
    return converted
