"""Validate Unity translation tables and bundled glyphs. Requires fonttools."""
from collections import Counter
import json
from pathlib import Path
import re
import sys

from fontTools.ttLib import TTFont

GAME = Path(__file__).resolve().parents[1] / "Assets/Game"
RESOURCES = GAME / "Resources"
TAGS = ("ko", "en", "fr", "it", "de", "es-ES", "ja", "zh-Hans", "zh-Hant")
COLUMNS = {tag: tag.replace("-", "") for tag in TAGS}
CJK = {"ja": "jp", "zh-Hans": "sc", "zh-Hant": "tc"}
ARG = re.compile(r"\{(\d+)(?:,\s*-?\d+)?(?::[^{}]*)?\}")
MARKUP = re.compile(r"</?(?:b|i|color|size|material|quad)(?:=[^<>]+)?>")


def unique_fields(pairs):
    obj = {}
    for key, value in pairs:
        if key in obj:
            raise ValueError(f"duplicate field {key}")
        obj[key] = value
    return obj


def signature(text):
    plain = text.replace("{{", "").replace("}}", "")
    if re.search(r"[{}]", ARG.sub("", plain)):
        raise ValueError("invalid format braces")
    return Counter(ARG.findall(plain)), Counter(MARKUP.findall(text))


def check_prints(scripts, rows, errors):
    """Resolve the pilot's composed IDs and test the same six slots as the keypad."""
    source = (scripts / "LocalizedPrint.cs").read_text("utf-8-sig")
    keys = {"map.ward." + key for key in re.findall(r'Room\("(\w+)"', source)}
    keys.update("record.guard." + key for key in re.findall(r'\bT\("(\w+)"', source))
    for group in re.findall(r'Row\(\d+,([^;]+)\);', source):
        keys.update("record.guard." + key for key in re.findall(r'"(\w+)"', group))
    products = re.findall(r'\("(Rx\w+)","([A-Z]?)"\)', source)
    keys.update("rx." + name for name, _ in products)
    for key in sorted(keys - rows.keys()):
        errors.append(f"LocalizedPrint: missing key {key}")
    order = re.search(r'MemoRows\s*=\s*\{([^}]+)\}', source)
    indices = [int(i) for i in re.findall(r'\d+', order[1])] if order else []
    safe = (scripts / "TrialSafe.cs").read_text("utf-8-sig")
    code = re.search(r'trialCode\s*=\s*"([A-Z]+)"', safe)
    if len(products) != 10 or len(set(indices)) != 6 or any(i >= len(products) for i in indices):
        errors.append("Invalid pharmacy sample list or memo order")
        return
    if not code or "".join(products[i][1] for i in indices) != "M" + code[1]:
        errors.append("Medicine memo no longer matches the safe")
    for tag, column in COLUMNS.items():
        labels = set()
        for i, (name, letter) in enumerate(products):
            text = rows.get("rx." + name, {}).get(column)
            if not isinstance(text, str):
                continue
            if text.count("{0}") != int(i in indices):
                errors.append(f"{name}/{tag}: incorrect masked slot count")
                continue
            label = text.replace("{0}", letter)
            if label in labels or (i in indices and label == text.replace("{0}", "X")):
                errors.append(f"{name}/{tag}: ambiguous medicine label")
            labels.add(label)


def check_reading(scripts, rows, errors):
    """Check dynamic chapter keys, legacy display literals and puzzle-critical tokens."""
    source = (scripts / "TranslatedReading.cs").read_text("utf-8-sig")
    chapters = re.findall(r'Section\("(\w+)",(\d+)', source) + [("guide", 12)]
    for name, length in chapters:
        expected = {f"book.{name}.{i:02}" for i in range(int(length))}
        actual = {key for key in rows if key.startswith(f"book.{name}.")}
        if expected != actual:
            errors.append(f"Reading section {name}: mismatched keys {sorted(expected ^ actual)}")

    originals = {row.get("ko") for row in rows.values()}
    # Record titles feed both the pickup banner and inventory. Only the page prose
    # in HospitalRecords is exempt from the literal checks below.
    records = (scripts / "HospitalRecords.cs").read_text("utf-8-sig")
    titles = re.search(r"static string RecordName\(RecordId id\).*?\}\);", records, re.S)
    if not titles:
        errors.append("HospitalRecords.cs: cannot locate RecordName for title validation")
    else:
        for title in re.findall(r'=>\s*"([^"]+)"', titles.group()):
            if title not in originals:
                errors.append(f"HospitalRecords.cs: unmapped record title {title!r}")
    # Older code uses display literals. Do not let edits silently bypass the translation.
    for path in scripts.glob("*.cs"):
        if path.stem in {"GameText", "HospitalTitle", "SurvivalGuide", "HospitalRecords", "ThoracicItems"}:
            continue  # language names, logo and manually grouped Korean prose
        for i, line in enumerate(path.read_text("utf-8-sig").splitlines(), 1):
            if line.strip().startswith("//"):
                continue
            for literal in re.findall(r'(?<![$@])"(?:[^"\\]|\\.)*"', line):
                if not re.search("[가-힣]", literal):
                    continue
                name = json.loads(literal)
                if path.stem == "HospitalInventory" and name in ("개", "알", "을 획득했다.", "를 획득했다."):
                    continue
                if name not in originals:
                    errors.append(f"{path.name}:{i}: unmapped source {literal}")

    for key, row in rows.items():
        ko = row.get("ko") or ""
        tokens = re.findall(r"[A-Z]{2}-\d{6}|Ω", ko)
        for tag, column in COLUMNS.items():
            text = row.get(column) or ""
            if tag != "ko" and re.search("[가-힣]", text):
                errors.append(f"{key}/{tag}: untranslated Korean")
            if re.findall(r"[A-Z]{2}-\d{6}|Ω", text) != tokens:
                errors.append(f"{key}/{tag}: changed code or symbol")
            if key.startswith("story.mapNumberMatch.") and re.findall(r"\d+", ko) != re.findall(r"\d+", text):
                errors.append(f"{key}/{tag}: changed puzzle number")


def check():
    errors = []
    ids, menus = {}, set()
    scripts = GAME / "Scripts"
    source = (scripts / "GameText.cs").read_text("utf-8-sig")
    choices = source.split("Choices={", 1)[1].split("};", 1)[0]
    names = dict(re.findall(r'\("([^"]+)","([^"]+)"\)', choices))
    if tuple(names) != TAGS:
        errors.append("GameText.Choices must match the nine supported locales")
    chars = {tag: set(names.get(tag, "") + "Ω←▲▼×호로라") for tag in TAGS}
    for path in sorted((RESOURCES / "Localization").rglob("*.json")):
        try:
            rows = json.loads(path.read_text("utf-8-sig"), object_pairs_hook=unique_fields)["entries"]
            if not isinstance(rows, list) or not rows:
                raise ValueError("expected a nonempty entries array")
        except (ValueError, KeyError, TypeError) as exc:
            errors.append(f"{path.name}: {exc}")
            continue
        for n, row in enumerate(rows, 1):
            key = row.get("id") if isinstance(row, dict) else None
            if not isinstance(key, str) or not re.fullmatch(r"[\w-]+(?:\.[\w-]+)+", key, re.ASCII):
                errors.append(f"{path.name} row {n}: invalid ID {key!r}")
                continue
            if key in ids:
                errors.append(f"{path.name}: duplicate ID {key}")
            ids[key] = row
            original = None
            for tag, column in COLUMNS.items():
                text = row.get(column)
                if not isinstance(text, str) or not text.strip():
                    errors.append(f"{key}/{tag}: missing translation")
                    continue
                if tag == "ko" and key.startswith("menu."):
                    if text in menus:
                        errors.append(f"{key}: ambiguous menu label {text}")
                    menus.add(text)
                try:
                    sig = signature(text)
                    if tag == "ko":
                        original = sig
                    elif original is not None and sig != original:
                        errors.append(f"{key}/{tag}: placeholders or tags differ from Korean")
                except ValueError as exc:
                    errors.append(f"{key}/{tag}: {exc}")
                chars[tag].update(MARKUP.sub("", text))
    if not ids:
        errors.append("no translation entries")
    for path in scripts.rglob("*.cs"):
        code = path.read_text("utf-8-sig")
        keys = set(re.findall(r'GameText\.(?:Get|Format)\(\s*"([^"]+)"\s*[,)]', code))
        keys.update(re.findall(r'"((?:bubble|line|record\.flyer)\.[\w.]+)"', code))
        for key in sorted(keys):
            if key not in ids:
                errors.append(f"{path.name}: unknown key {key}")
    check_prints(scripts, ids, errors)
    check_reading(scripts, ids, errors)
    fonts = {}
    for tag in TAGS:
        file = f"Fonts/NotoSansCJK{CJK[tag]}-Medium.otf" if tag in CJK else "Pretendard-Medium.otf"
        if file not in fonts:
            with TTFont(RESOURCES / file, lazy=True) as font:
                fonts[file] = set(font.getBestCmap())
            if "includeFontData: 1" not in (RESOURCES / (file + ".meta")).read_text("utf-8-sig"):
                errors.append(f"{file}: font data must be included in the player")
        missing = sorted(c for c in chars[tag] | chars["ko"] if not c.isspace() and ord(c) not in fonts[file])
        if missing:
            errors.append(f"{tag}/{file}: missing glyphs {''.join(missing)}")
    if errors:
        raise SystemExit("\n".join(errors))
    print(f"PASS: {len(ids)} keys x {len(TAGS)} locales, {len(fonts)} fonts including Korean fallback")


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    check()
