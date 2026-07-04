import json
from pathlib import Path

def test_protection_wellformed():
    data = json.loads((Path(__file__).parent / "protection.json").read_text(encoding="utf-8"))
    assert isinstance(data.get("whole_file", []), list)
    assert isinstance(data.get("literals", {}), dict)
    for f, lits in data.get("literals", {}).items():
        assert isinstance(lits, list)
        assert all(isinstance(x, str) and x for x in lits)

def test_globalsuppressions_protected():
    data = json.loads((Path(__file__).parent / "protection.json").read_text(encoding="utf-8"))
    assert any(p.endswith("GlobalSuppressions.vb") for p in data.get("whole_file", []))
