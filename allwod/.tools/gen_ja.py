"""生成 allwod/src/JapaneseData.cs —— 日文读音表。

数据源与优先级（后者覆盖前者）：
  1. kanjidic2      单字音读/训读/名乘，做兜底与统计模型
  2. JMdict         汉字词 → 假名读音（东京、会社、大学这类复合词）
  3. enamdict       姓名地名的候选读音池，用统计模型消歧
  4. 名字数据集      first_name_{man,woman}_org.csv：汉字写法 → 读音（按读音分组的规模定常见度）
  5. 姓氏数据集      last_name_org.csv（1997 条，带罗马字）+ myoji-yurai-readings.csv（5000 条，按人口排序）
  6. 人工表         少量必须钉死的读法

输出两段 gzip+base64：词表 surface->romaji、单字表 codepoint->romaji。
"""
from __future__ import annotations

import base64
import csv
import gzip
import io
import math
import re
import time
from collections import defaultdict
from pathlib import Path

BASE = Path(__file__).resolve().parent
OUT = BASE.parent / "src" / "JapaneseData.cs"
KANJI = re.compile(r"^[\u3005\u3006\u30F6\u3400-\u4DBF\u4E00-\u9FFF]+$")
NAME = re.compile(r"^[\u3005\u3006\u30CE\u30F6\u3400-\u4DBF\u4E00-\u9FFF]+$")
ENTRY = re.compile(r"<entry>(.*?)</entry>", re.S)
KEB = re.compile(r"<keb>(.*?)</keb>", re.S)
REB = re.compile(r"<reb>(.*?)</reb>", re.S)
CHARACTER = re.compile(r"<character>(.*?)</character>", re.S)
LITERAL = re.compile(r"<literal>(.*?)</literal>", re.S)
ON = re.compile(r'<reading r_type="ja_on">(.*?)</reading>', re.S)
KUN = re.compile(r'<reading r_type="ja_kun">(.*?)</reading>', re.S)
NANORI = re.compile(r"<nanori>(.*?)</nanori>", re.S)

VOICED = {
    "か": "が", "き": "ぎ", "く": "ぐ", "け": "げ", "こ": "ご",
    "さ": "ざ", "し": "じ", "す": "ず", "せ": "ぜ", "そ": "ぞ",
    "た": "だ", "ち": "ぢ", "つ": "づ", "て": "で", "と": "ど",
    "は": "ば", "ひ": "び", "ふ": "ぶ", "へ": "べ", "ほ": "ぼ",
}
SEMI = {"は": "ぱ", "ひ": "ぴ", "ふ": "ぷ", "へ": "ぺ", "ほ": "ぽ"}

KANA = {
    "あ": "a", "い": "i", "う": "u", "え": "e", "お": "o",
    "か": "ka", "き": "ki", "く": "ku", "け": "ke", "こ": "ko",
    "さ": "sa", "し": "shi", "す": "su", "せ": "se", "そ": "so",
    "た": "ta", "ち": "chi", "つ": "tsu", "て": "te", "と": "to",
    "な": "na", "に": "ni", "ぬ": "nu", "ね": "ne", "の": "no",
    "は": "ha", "ひ": "hi", "ふ": "fu", "へ": "he", "ほ": "ho",
    "ま": "ma", "み": "mi", "む": "mu", "め": "me", "も": "mo",
    "や": "ya", "ゆ": "yu", "よ": "yo",
    "ら": "ra", "り": "ri", "る": "ru", "れ": "re", "ろ": "ro",
    "わ": "wa", "ゐ": "i", "ゑ": "e", "を": "o", "ん": "n",
    "が": "ga", "ぎ": "gi", "ぐ": "gu", "げ": "ge", "ご": "go",
    "ざ": "za", "じ": "ji", "ず": "zu", "ぜ": "ze", "ぞ": "zo",
    "だ": "da", "ぢ": "ji", "づ": "zu", "で": "de", "ど": "do",
    "ば": "ba", "び": "bi", "ぶ": "bu", "べ": "be", "ぼ": "bo",
    "ぱ": "pa", "ぴ": "pi", "ぷ": "pu", "ぺ": "pe", "ぽ": "po",
    "ゔ": "vu", "ゎ": "wa", "ぁ": "a", "ぃ": "i", "ぅ": "u", "ぇ": "e", "ぉ": "o",
    "ゃ": "ya", "ゅ": "yu", "ょ": "yo",
}
COMBO = {
    "きゃ": "kya", "きゅ": "kyu", "きょ": "kyo", "きぇ": "kye",
    "しゃ": "sha", "しゅ": "shu", "しょ": "sho", "しぇ": "she",
    "ちゃ": "cha", "ちゅ": "chu", "ちょ": "cho", "ちぇ": "che",
    "にゃ": "nya", "にゅ": "nyu", "にょ": "nyo",
    "ひゃ": "hya", "ひゅ": "hyu", "ひょ": "hyo",
    "みゃ": "mya", "みゅ": "myu", "みょ": "myo",
    "りゃ": "rya", "りゅ": "ryu", "りょ": "ryo",
    "ぎゃ": "gya", "ぎゅ": "gyu", "ぎょ": "gyo",
    "じゃ": "ja", "じゅ": "ju", "じょ": "jo", "じぇ": "je",
    "びゃ": "bya", "びゅ": "byu", "びょ": "byo",
    "ぴゃ": "pya", "ぴゅ": "pyu", "ぴょ": "pyo",
    "ふぁ": "fa", "ふぃ": "fi", "ふぇ": "fe", "ふぉ": "fo", "ふゅ": "fyu",
    "てぃ": "ti", "てゅ": "tyu", "でぃ": "di", "でゅ": "dyu",
    "うぃ": "wi", "うぇ": "we", "うぉ": "wo",
    "ゔぁ": "va", "ゔぃ": "vi", "ゔぇ": "ve", "ゔぉ": "vo",
    "とぅ": "tu", "どぅ": "du", "つぁ": "tsa", "つぃ": "tsi", "つぇ": "tse", "つぉ": "tso",
    "いぇ": "ye",
}


def to_hiragana(text: str) -> str:
    return "".join(chr(ord(c) - 0x60) if 0x30A1 <= ord(c) <= 0x30F6 else c for c in text)


def kana_to_romaji(text: str) -> str:
    s = to_hiragana(text)
    out: list[str] = []
    i = 0
    while i < len(s):
        ch = s[i]
        if ch == "っ":
            nxt = ""
            if i + 2 <= len(s) and s[i + 1:i + 3] in COMBO:
                nxt = COMBO[s[i + 1:i + 3]]
                i += 2
            elif i + 1 < len(s):
                nxt = KANA.get(s[i + 1], "")
                i += 1
            else:
                i += 1
            if nxt.startswith("ch"):
                out.append("t" + nxt)
            elif nxt:
                out.append(nxt[0] + nxt)
            continue
        if ch == "ー":
            for prev in reversed(out):
                vowel = next((v for v in reversed(prev) if v in "aiueo"), "")
                if vowel:
                    out.append(vowel)
                    break
            i += 1
            continue
        if i + 2 <= len(s) and s[i:i + 2] in COMBO:
            out.append(COMBO[s[i:i + 2]])
            i += 2
            continue
        if ch in KANA:
            out.append(KANA[ch])
        i += 1
    return "".join(out)


def read_gzip_text(path: Path, encoding: str = "utf-8") -> str:
    with gzip.open(path, "rb") as f:
        return f.read().decode(encoding, errors="replace")


def load_kanjidic() -> tuple[dict[str, set[str]], set[str]]:
    readings: dict[str, set[str]] = defaultdict(set)
    common: set[str] = set()
    text = read_gzip_text(BASE / "kanjidic2.xml.gz")
    for block in CHARACTER.findall(text):
        literal = LITERAL.search(block)
        if not literal:
            continue
        char = literal.group(1)
        common.add(char)
        for pattern in (ON, KUN, NANORI):
            for raw in pattern.findall(block):
                value = to_hiragana(raw.strip())
                if pattern is KUN:
                    value = value.split(".")[0]
                value = value.rstrip("ー")
                if value:
                    readings[char].add(value)
    return readings, common


def variants(piece: str) -> list[str]:
    forms = [piece]
    if piece:
        first = piece[0]
        if first in VOICED:
            forms.append(VOICED[first] + piece[1:])
        if first in SEMI:
            forms.append(SEMI[first] + piece[1:])
    return forms


def alignments(surface: str, reading: str, readings: dict[str, set[str]]) -> list[tuple[str, ...]]:
    n = len(surface)
    length = len(reading)

    def walk(start: int, index: int) -> list[tuple[str, ...]]:
        if index == n:
            return [()] if start == length else []
        results: list[tuple[str, ...]] = []
        char = surface[index]
        if char == "ノ":
            allowed = {"の"}
        elif char == "ヶ":
            allowed = {"か", "が", "こ"}
        else:
            allowed = set()
            for base in readings.get(char, ()):
                allowed.update(variants(base))
        for size in range(1, 7):
            if start + size > length:
                break
            piece = reading[start:start + size]
            if piece in allowed:
                for rest in walk(start + size, index + 1):
                    results.append((piece,) + rest)
        return results

    return walk(0, 0)


class Model:
    def __init__(self) -> None:
        self.counts: dict[tuple[str, int], dict[str, float]] = defaultdict(lambda: defaultdict(float))

    def learn(self, surface: str, pieces: tuple[str, ...], weight: float = 1.0) -> None:
        for position, (char, piece) in enumerate(zip(surface, pieces)):
            self.counts[(char, 0 if position == 0 else 1)][piece] += weight

    def score(self, surface: str, pieces: tuple[str, ...]) -> float:
        total = 0.0
        for position, (char, piece) in enumerate(zip(surface, pieces)):
            bucket = self.counts.get((char, 0 if position == 0 else 1))
            if not bucket:
                total -= 12.0
                continue
            total += math.log((bucket.get(piece, 0) + 0.05) / (sum(bucket.values()) + 1.0))
        return total


def load_names() -> dict[str, set[str]]:
    names: dict[str, set[str]] = defaultdict(set)
    text = read_gzip_text(BASE / "enamdict.gz", "euc_jp")
    for line in text.splitlines():
        if "[" not in line:
            continue
        surface, _, rest = line.partition(" [")
        reading, _, _ = rest.partition("]")
        surface = surface.strip()
        reading = to_hiragana(reading.strip()).replace(" ", "")
        if not surface or not NAME.match(surface) or not 1 <= len(surface) <= 3 or not reading:
            continue
        names[surface].add(reading)
    return names


def load_jmdict() -> dict[str, str]:
    """JMdict 的读音按词条顺序，第一条是该词的标准读法，直接采用。"""
    words: dict[str, str] = {}
    text = read_gzip_text(BASE / "JMdict.gz")
    for block in ENTRY.findall(text):
        rebs = [to_hiragana(r.strip()) for r in REB.findall(block) if r.strip()]
        if not rebs:
            continue
        reading = rebs[0]
        for keb in KEB.findall(block):
            if KANJI.match(keb) and 2 <= len(keb) <= 4 and keb not in words:
                words[keb] = reading
    return words


def load_surnames() -> dict[str, str]:
    """姓氏：先取人口排序表，再用带罗马字的那份校正。"""
    surnames: dict[str, str] = {}
    with (BASE / "myoji-yurai-readings.csv").open(encoding="utf-8") as f:
        for row in csv.reader(f):
            if len(row) < 2 or not row[0].strip():
                continue
            surface = row[0].strip()
            reading = to_hiragana(row[1].split("|")[0].strip())
            romaji = kana_to_romaji(reading)
            if romaji:
                surnames[surface] = romaji
    with (BASE / "last_name_org.csv").open(encoding="utf-8-sig") as f:
        for row in csv.reader(f):
            if len(row) < 4 or not row[0].strip():
                continue
            surnames[row[0].strip()] = row[3].strip()
    return surnames


def load_given_names() -> dict[str, str]:
    """名字：同一读音下写法越多，说明这个读音越常用，据此给写法定读音。"""
    groups: dict[str, list[str]] = defaultdict(list)      # 读音 -> 写法列表
    romaji_of: dict[str, str] = {}
    for name in ("first_name_man_org.csv", "first_name_woman_org.csv"):
        path = BASE / name
        if not path.exists():
            continue
        with path.open(encoding="utf-8-sig") as f:
            for row in csv.reader(f):
                if len(row) < 3:
                    continue
                reading, romaji, spellings = row[0].strip(), row[1].strip(), row[2]
                if not reading or not romaji:
                    continue
                romaji_of[reading] = romaji
                for spelling in spellings.split(","):
                    spelling = spelling.strip()
                    if spelling:
                        groups[reading].append(spelling)
    best: dict[str, tuple[int, str]] = {}
    for reading, spellings in groups.items():
        size = len(spellings)
        for spelling in spellings:
            current = best.get(spelling)
            if current is None or size > current[0]:
                best[spelling] = (size, romaji_of[reading])
    return {spelling: romaji for spelling, (_size, romaji) in best.items()}


CURATED_GIVEN = {
    "葵": "aoi", "凛": "rin", "蓮": "ren", "翔": "shou", "陽菜": "hina", "結衣": "yui",
    "美咲": "misaki", "愛": "ai", "彩": "aya", "綾": "aya", "瞳": "hitomi", "楓": "kaede",
    "桜": "sakura", "桃": "momo", "杏": "an", "柚": "yuzu", "芽衣": "mei", "芽依": "mei",
    "心春": "koharu", "陽翔": "haruto", "悠斗": "yuuto", "大翔": "hiroto", "湊": "minato",
    "樹": "itsuki", "颯": "sou", "駿": "shun", "陸": "riku", "海斗": "kaito", "海翔": "kaito",
    "健太": "kenta", "翔太": "shouta", "亮太": "ryouta", "拓海": "takumi", "大和": "yamato",
    "悠真": "yuuma", "陽斗": "haruto", "一郎": "ichirou", "次郎": "jirou", "三郎": "saburou",
    "太郎": "tarou", "花子": "hanako", "誠": "makoto", "健": "ken", "亮": "ryou",
    "直樹": "naoki", "拓也": "takuya", "大輔": "daisuke", "隆": "takashi", "実": "minoru",
    "進": "susumu", "恵": "megumi", "由美": "yumi", "真由": "mayu", "千尋": "chihiro",
    "千夏": "chinatsu", "美羽": "miu", "美月": "mitsuki", "美優": "miyu", "優花": "yuuka",
    "優奈": "yuuna", "七海": "nanami", "詩織": "shiori", "沙耶": "saya", "玲奈": "rena",
    "香織": "kaori", "真央": "mao", "未来": "mirai", "光": "hikaru", "望": "nozomi",
}

CURATED = {
    "東京": "toukyou", "大阪": "oosaka", "京都": "kyouto", "北海道": "hokkaidou", "沖縄": "okinawa",
    "日本": "nihon", "学校": "gakkou", "会社": "kaisha", "世界": "sekai", "王都": "outo",
    "五十嵐": "igarashi", "一ノ瀬": "ichinose", "宇都宮": "utsunomiya", "綾小路": "ayanokouji",
    "西園寺": "saionji", "豊臣": "toyotomi", "明智": "akechi", "長宗我部": "chousokabe",
}


def pack(lines: list[str]) -> tuple[str, int]:
    raw = "\n".join(lines).encode("utf-8")
    buffer = io.BytesIO()
    with gzip.GzipFile(fileobj=buffer, mode="wb", compresslevel=9, mtime=0) as gz:
        gz.write(raw)
    packed = base64.b64encode(buffer.getvalue()).decode("ascii")
    chunks = [packed[i:i + 8192] for i in range(0, len(packed), 8192)]
    return "\n        + ".join(f'"{c}"' for c in chunks), len(buffer.getvalue())


def main() -> None:
    started = time.time()
    readings, _common = load_kanjidic()
    print(f"kanjidic {len(readings)} 字，{time.time() - started:.1f}s", flush=True)

    names = load_names()
    print(f"姓名候选 {len(names)}，{time.time() - started:.1f}s", flush=True)
    words = load_jmdict()
    print(f"JMdict {len(words)}，{time.time() - started:.1f}s", flush=True)
    surnames = load_surnames()
    print(f"姓氏 {len(surnames)}，{time.time() - started:.1f}s", flush=True)
    given = load_given_names()
    print(f"名字 {len(given)}，{time.time() - started:.1f}s", flush=True)

    model = Model()
    trained = 0
    for surface, candidates in names.items():
        if len(candidates) != 1:
            continue
        reading = next(iter(candidates))
        options = alignments(surface, reading, readings)
        if not options:
            continue
        trained += 1
        weight = 1.0 / len(options)
        for option in options:
            model.learn(surface, option, weight)
    print(f"训练样本 {trained}，分布 {len(model.counts)}，{time.time() - started:.1f}s", flush=True)

    def decide(surface: str, candidates: set[str]) -> str | None:
        best = None
        best_score = None
        for reading in sorted(candidates):
            options = alignments(surface, reading, readings)
            if not options:
                continue
            score = max(model.score(surface, option) for option in options)
            if best_score is None or score > best_score:
                best, best_score = reading, score
        return best

    table: dict[str, str] = {}
    for surface, candidates in names.items():
        reading = next(iter(candidates)) if len(candidates) == 1 else decide(surface, candidates)
        if reading:
            romaji = kana_to_romaji(reading)
            if romaji:
                table[surface] = romaji
    print(f"姓名入表 {len(table)}，{time.time() - started:.1f}s", flush=True)

    # JMdict 的词条比 enamdict 的姓名候选可靠，覆盖之
    for surface, reading in words.items():
        romaji = kana_to_romaji(reading)
        if romaji:
            table[surface] = romaji
    print(f"并入词条后 {len(table)}，{time.time() - started:.1f}s", flush=True)

    table.update(given)      # 名字数据比 enamdict 可靠
    table.update(surnames)   # 姓氏数据最可靠
    table.update(CURATED_GIVEN)
    table.update(CURATED)
    print(f"并入姓名后 {len(table)}，{time.time() - started:.1f}s", flush=True)

    merged: dict[str, dict[str, float]] = defaultdict(lambda: defaultdict(float))
    for (char, _position), bucket in model.counts.items():
        for piece, count in bucket.items():
            merged[char][piece] += count
    singles: dict[str, str] = {}
    for char, bucket in merged.items():
        piece = max(bucket.items(), key=lambda kv: kv[1])[0]
        romaji = kana_to_romaji(piece)
        if romaji:
            singles[char] = romaji
    for char, forms in readings.items():
        if char in singles:
            continue
        for form in sorted(forms, key=len):
            romaji = kana_to_romaji(form)
            if romaji:
                singles[char] = romaji
                break

    words_blob, words_gz = pack([f"{k}\t{v}" for k, v in sorted(table.items())])
    chars_blob, chars_gz = pack([f"{ord(k):x}\t{v}" for k, v in sorted(singles.items())])
    print(f"gzip：词表 {words_gz // 1024} KB，单字 {chars_gz // 1024} KB", flush=True)

    source = [
        "// <auto-generated>",
        "// 由 allwod/.tools/gen_ja.py 生成，请勿手改。",
        f"// 词表 {len(table)} 条（姓氏 {len(surnames)}、名字 {len(given)}、JMdict {len(words)}、姓名池 {len(names)}、人工 {len(CURATED)}）。",
        f"// gzip 后：词表 {words_gz} 字节，单字 {chars_gz} 字节。",
        "// </auto-generated>",
        "namespace AllWod;",
        "",
        "internal static class JapaneseData",
        "{",
        f"    internal const int WordCount = {len(table)};",
        f"    internal const int CharCount = {len(singles)};",
        "    internal const string Words =",
        "        " + words_blob + ";",
        "    internal const string Chars =",
        "        " + chars_blob + ";",
        "}",
    ]
    OUT.write_text("\n".join(source) + "\n", encoding="utf-8")
    print(f"saved {OUT.stat().st_size} B，{time.time() - started:.1f}s", flush=True)

    for probe in ["山田", "鈴木", "佐藤", "渡辺", "東京", "大学", "田中", "高橋", "小林", "小野寺",
                  "長谷川", "五十嵐", "一ノ瀬", "宇都宮", "綾小路", "花子", "太郎", "陽菜", "結衣", "葵"]:
        print(f"  {probe} -> {table.get(probe, '(无词条)')}")


if __name__ == "__main__":
    main()
