"""
USFM Bible Parser + MongoDB Importer
Supports: Afaan Oromo, Amharic, Tigrinya, Sidama, and any other USFM Bible

Requirements:
    pip install pymongo

Usage:
    python usfm_parser.py --file path/to/bible.usfm --lang oromo
    python usfm_parser.py --folder path/to/usfm_folder --lang amharic
    python usfm_parser.py --folder path/to/usfm_folder --lang tigrinya --validate-only
    python usfm_parser.py --folder path/to/usfm_folder --lang sidama --json output.json
"""

from __future__ import annotations

import re
import json
import argparse
from pathlib import Path
from pymongo import MongoClient, UpdateOne

# ── Known Bible structure for validation ──────────────────────────────────────
BIBLE_BOOK_VERSE_COUNTS = {
    "GEN": 1533, "EXO": 1213, "LEV": 859,  "NUM": 1288, "DEU": 959,
    "JOS": 658,  "JDG": 618,  "RUT": 85,   "1SA": 810,  "2SA": 695,
    "1KI": 816,  "2KI": 719,  "1CH": 942,  "2CH": 822,  "EZR": 280,
    "NEH": 406,  "EST": 167,  "JOB": 1070, "PSA": 2461, "PRO": 915,
    "ECC": 222,  "SNG": 117,  "ISA": 1292, "JER": 1364, "LAM": 154,
    "EZK": 1273, "DAN": 357,  "HOS": 197,  "JOL": 73,   "AMO": 146,
    "OBA": 21,   "JON": 48,   "MIC": 105,  "NAM": 47,   "HAB": 56,
    "ZEP": 53,   "HAG": 38,   "ZEC": 211,  "MAL": 55,   "MAT": 1071,
    "MRK": 678,  "LUK": 1151, "JHN": 879,  "ACT": 1007, "ROM": 433,
    "1CO": 437,  "2CO": 257,  "GAL": 149,  "EPH": 155,  "PHP": 104,
    "COL": 95,   "1TH": 89,   "2TH": 47,   "1TI": 113,  "2TI": 83,
    "TIT": 46,   "PHM": 25,   "HEB": 303,  "JAS": 108,  "1PE": 105,
    "2PE": 61,   "1JN": 105,  "2JN": 13,   "3JN": 14,   "JUD": 25,
    "REV": 404,
}

OT_BOOKS = {
    "GEN", "EXO", "LEV", "NUM", "DEU", "JOS", "JDG", "RUT",
    "1SA", "2SA", "1KI", "2KI", "1CH", "2CH", "EZR", "NEH",
    "EST", "JOB", "PSA", "PRO", "ECC", "SNG", "ISA", "JER",
    "LAM", "EZK", "DAN", "HOS", "JOL", "AMO", "OBA", "JON",
    "MIC", "NAM", "HAB", "ZEP", "HAG", "ZEC", "MAL",
}

BOOK_NAMES = {
    "GEN": "Genesis",       "EXO": "Exodus",         "LEV": "Leviticus",
    "NUM": "Numbers",       "DEU": "Deuteronomy",     "JOS": "Joshua",
    "JDG": "Judges",        "RUT": "Ruth",            "1SA": "1 Samuel",
    "2SA": "2 Samuel",      "1KI": "1 Kings",         "2KI": "2 Kings",
    "1CH": "1 Chronicles",  "2CH": "2 Chronicles",    "EZR": "Ezra",
    "NEH": "Nehemiah",      "EST": "Esther",           "JOB": "Job",
    "PSA": "Psalms",        "PRO": "Proverbs",         "ECC": "Ecclesiastes",
    "SNG": "Song of Solomon","ISA": "Isaiah",          "JER": "Jeremiah",
    "LAM": "Lamentations",  "EZK": "Ezekiel",         "DAN": "Daniel",
    "HOS": "Hosea",         "JOL": "Joel",             "AMO": "Amos",
    "OBA": "Obadiah",       "JON": "Jonah",            "MIC": "Micah",
    "NAM": "Nahum",         "HAB": "Habakkuk",         "ZEP": "Zephaniah",
    "HAG": "Haggai",        "ZEC": "Zechariah",        "MAL": "Malachi",
    "MAT": "Matthew",       "MRK": "Mark",             "LUK": "Luke",
    "JHN": "John",          "ACT": "Acts",             "ROM": "Romans",
    "1CO": "1 Corinthians", "2CO": "2 Corinthians",   "GAL": "Galatians",
    "EPH": "Ephesians",     "PHP": "Philippians",      "COL": "Colossians",
    "1TH": "1 Thessalonians","2TH": "2 Thessalonians","1TI": "1 Timothy",
    "2TI": "2 Timothy",     "TIT": "Titus",            "PHM": "Philemon",
    "HEB": "Hebrews",       "JAS": "James",            "1PE": "1 Peter",
    "2PE": "2 Peter",       "1JN": "1 John",           "2JN": "2 John",
    "3JN": "3 John",        "JUD": "Jude",             "REV": "Revelation",
}

# Verse order index for sorting
BOOK_ORDER = list(BOOK_NAMES.keys())


# ── USFM Parser ───────────────────────────────────────────────────────────────
def parse_usfm(filepath: str) -> list[dict]:
    """Parse a USFM file and return a list of verse documents."""
    verses = []
    book_code = None
    chapter = None
    current_verse_num = None
    current_verse_text = []

    with open(filepath, "r", encoding="utf-8") as f:
        lines = f.readlines()

    def flush_verse():
        if book_code and chapter is not None and current_verse_num and current_verse_text:
            text = " ".join(current_verse_text).strip()
            text = re.sub(r"\s+", " ", text)
            if text:
                verses.append({
                    "language": None,  # filled in later
                    "book_code": book_code,
                    "book_name": BOOK_NAMES.get(book_code, book_code),
                    "chapter": int(chapter),
                    "verse": int(re.sub(r"[^0-9].*", "", current_verse_num)),
                    "text": text,
                    "testament": "OT" if book_code in OT_BOOKS else "NT",
                })

    for line in lines:
        line = line.strip()

        if line.startswith(r"\id "):
            flush_verse()
            current_verse_num = None
            current_verse_text = []
            parts = line.split()
            book_code = parts[1].upper() if len(parts) > 1 else None

        elif line.startswith(r"\c "):
            flush_verse()
            current_verse_num = None
            current_verse_text = []
            parts = line.split()
            try:
                chapter = int(parts[1]) if len(parts) > 1 else None
            except ValueError:
                chapter = None

        elif line.startswith(r"\v "):
            flush_verse()
            current_verse_text = []
            parts = line.split(None, 2)
            current_verse_num = parts[1] if len(parts) > 1 else None
            # Handle verse ranges like "16-17" — use the first number
            if current_verse_num and "-" in current_verse_num:
                current_verse_num = current_verse_num.split("-")[0]
            if len(parts) > 2:
                current_verse_text.append(clean_usfm_tags(parts[2]))

        elif line and not line.startswith("\\") and current_verse_num:
            current_verse_text.append(clean_usfm_tags(line))

        elif current_verse_num and line.startswith("\\"):
            cleaned = clean_usfm_tags(line)
            if cleaned.strip():
                current_verse_text.append(cleaned)

    flush_verse()
    return verses


def clean_usfm_tags(text: str) -> str:
    """Remove USFM markers and inline tags from text."""
    # Remove footnote/cross-ref blocks first (greedy within line)
    text = re.sub(r"\\f\b.*?\\f\*", "", text)
    text = re.sub(r"\\x\b.*?\\x\*", "", text)
    text = re.sub(r"\\fe\b.*?\\fe\*", "", text)
    # Remove remaining markers (e.g. \nd, \wj, \add, \q1, \p)
    text = re.sub(r"\\[a-zA-Z0-9]+\*?", " ", text)
    return text.strip()


# ── Validation ────────────────────────────────────────────────────────────────
def validate(verses: list[dict], language: str) -> dict:
    report = {
        "language": language,
        "total_verses": len(verses),
        "expected_total": 31102,
        "books_found": 0,
        "issues": [],
    }

    books: dict[str, list[dict]] = {}
    for v in verses:
        books.setdefault(v["book_code"], []).append(v)

    report["books_found"] = len(books)

    for book_code, book_verses in books.items():
        expected = BIBLE_BOOK_VERSE_COUNTS.get(book_code)
        actual = len(book_verses)

        if expected and actual != expected:
            direction = "missing" if actual < expected else "extra"
            report["issues"].append(
                f"{book_code} ({BOOK_NAMES.get(book_code, book_code)}): "
                f"expected {expected}, found {actual} "
                f"({direction} {abs(expected - actual)})"
            )

        # Check for gaps in verse numbering within each chapter
        chapters: dict[int, list[int]] = {}
        for v in book_verses:
            chapters.setdefault(v["chapter"], []).append(v["verse"])

        for ch, v_nums in chapters.items():
            v_nums_sorted = sorted(v_nums)
            for i in range(len(v_nums_sorted) - 1):
                if v_nums_sorted[i + 1] - v_nums_sorted[i] > 1:
                    report["issues"].append(
                        f"{book_code} ch.{ch}: gap between "
                        f"v{v_nums_sorted[i]} and v{v_nums_sorted[i+1]}"
                    )

    empty = [v for v in verses if not v["text"].strip()]
    if empty:
        report["issues"].append(f"{len(empty)} verses have empty text")

    report["status"] = "PASSED" if not report["issues"] else f"{len(report['issues'])} issues found"
    return report


# ── MongoDB Import ─────────────────────────────────────────────────────────────
def import_to_mongodb(verses: list[dict], language: str, mongo_uri: str):
    client = MongoClient(mongo_uri)
    db = client["bible_db"]
    collection = db["verses"]

    lang_lower = language.lower()
    for v in verses:
        v["language"] = lang_lower

    # Upsert to avoid duplicates on re-import
    ops = [
        UpdateOne(
            {
                "language": v["language"],
                "book_code": v["book_code"],
                "chapter": v["chapter"],
                "verse": v["verse"],
            },
            {"$set": v},
            upsert=True,
        )
        for v in verses
    ]

    if ops:
        result = collection.bulk_write(ops, ordered=False)
        print(f"  Upserted {result.upserted_count} new, modified {result.modified_count} existing verses")

    # Create indexes
    collection.create_index(
        [("language", 1), ("book_code", 1), ("chapter", 1), ("verse", 1)],
        unique=True,
        name="unique_verse",
    )
    collection.create_index([("language", 1), ("text", "text")], name="text_search")
    print("  Indexes ensured")

    client.close()


# ── Save to JSON ───────────────────────────────────────────────────────────────
def save_to_json(verses: list[dict], output_path: str):
    with open(output_path, "w", encoding="utf-8") as f:
        json.dump(verses, f, ensure_ascii=False, indent=2)
    print(f"Saved {len(verses)} verses to {output_path}")


# ── CLI Entry Point ────────────────────────────────────────────────────────────
def main():
    parser = argparse.ArgumentParser(
        description="Parse USFM Bible files and import to MongoDB"
    )
    parser.add_argument("--file", help="Path to a single .usfm file")
    parser.add_argument("--folder", help="Path to folder containing .usfm files (one per book)")
    parser.add_argument("--lang", required=True, help="Language name e.g. oromo, amharic, tigrinya")
    parser.add_argument("--mongo", default="mongodb://localhost:27017", help="MongoDB URI")
    parser.add_argument("--json", help="Also save output to a JSON file")
    parser.add_argument("--validate-only", action="store_true", help="Validate only, skip MongoDB import")
    args = parser.parse_args()

    all_verses: list[dict] = []

    if args.file:
        print(f"Parsing {args.file}...")
        all_verses = parse_usfm(args.file)

    elif args.folder:
        folder = Path(args.folder)
        usfm_files = sorted(folder.glob("*.usfm")) + sorted(folder.glob("*.SFM"))
        if not usfm_files:
            print(f"No .usfm or .SFM files found in {folder}")
            return
        print(f"Found {len(usfm_files)} USFM files in {folder}")
        for usfm_file in usfm_files:
            print(f"  Parsing {usfm_file.name}...")
            all_verses.extend(parse_usfm(str(usfm_file)))

    else:
        print("Please provide --file or --folder")
        return

    print(f"\nTotal verses parsed: {len(all_verses)}")

    # Validate
    print(f"\nValidating '{args.lang}' Bible...")
    report = validate(all_verses, args.lang)
    print(f"  Status      : {report['status']}")
    print(f"  Books found : {report['books_found']}/66")
    print(f"  Total verses: {report['total_verses']} (expected ~31,102 for full Bible)")
    if report["issues"]:
        print(f"\n  Issues ({len(report['issues'])}):")
        for issue in report["issues"][:20]:
            print(f"    {issue}")
        if len(report["issues"]) > 20:
            print(f"    ... and {len(report['issues']) - 20} more")

    if args.json:
        # Tag language before saving
        for v in all_verses:
            v["language"] = args.lang.lower()
        save_to_json(all_verses, args.json)

    if not args.validate_only:
        print(f"\nImporting to MongoDB ({args.mongo})...")
        import_to_mongodb(all_verses, args.lang, args.mongo)

    print("\nDone!")


if __name__ == "__main__":
    main()
