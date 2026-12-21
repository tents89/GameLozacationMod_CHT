"""Run with Python 3 after the first zh_cn launch, from the game directory."""
import json
import re
import struct
from pathlib import Path

root = Path(__file__).resolve().parents[2]
b = (root / "Graveyard Keeper_Data/resources.assets").read_bytes()
folder = root / "BepInEx/plugins/TraditionalChinese/_cache"
table = json.loads((folder / "_translate.json").read_text(encoding="utf-8-sig"))["Text"]

# Unity length-prefixed, 4-byte aligned strings in this game's serialized GJL.
def number(offset):
    return struct.unpack_from("<I", b, offset)[0]


def read_array(offset):
    values = []
    count = number(offset)
    offset += 4
    for _ in range(count):
        end = offset + 4 + number(offset)
        values.append(b[offset + 4:end].decode())
        offset = (end + 3) & ~3
    return values, offset


keys, start = read_array(b.index(b"lng_zh_cn") + 24)
lines, _ = read_array(start)
assert len(keys) == len(lines) == len(table) and set(keys) == table.keys()
tokens = re.compile(r"%[0-9]+|\([A-Za-z0-9_]+\)|\[[^\]]+\]|[<>\n]|&#xA;")
for key, original in zip(keys, lines):
    assert bool(original) == bool(table[key]), key
    assert tokens.findall(original) == tokens.findall(table[key]), (key, original, table[key])
assert table["resolution"] == "解析度"
assert table["Loading prompt"] == "正在載入..."
assert table["exit"] == "離開遊戲"
assert table["enabled"] == table["vsync_on"] == "已啟用"
assert table["task_s_ev_22_make_amulet"].endswith("護身符")
print("Verified", len(keys), "entries,", sum(table[k] != v for k, v in zip(keys, lines)), "changed")
