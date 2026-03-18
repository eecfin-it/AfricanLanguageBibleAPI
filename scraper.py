"""
eBible.org African Bible Scraper + MongoDB Importer

Pipeline:
  Scrape eBible.org catalog → filter Africa → auto-download USFM zips
  → parse all books → import into MongoDB with country/language metadata

Requirements:
    pip install requests beautifulsoup4 pymongo

Usage:
    # Full pipeline (all freely redistributable African Bibles)
    python scraper.py --mongo mongodb://localhost:27017

    # Dry run — see what would be downloaded, no network calls after catalog
    python scraper.py --dry-run

    # Filter to one country
    python scraper.py --country Ethiopia

    # Limit for quick testing
    python scraper.py --limit 3

    # Skip already-imported translations
    python scraper.py --resume
"""

from __future__ import annotations

import argparse
import io
import json
import re
import shutil
import time
import zipfile
from datetime import datetime, timezone
from pathlib import Path

import requests
from bs4 import BeautifulSoup
from pymongo import MongoClient, UpdateOne

from usfm_parser import BOOK_NAMES, OT_BOOKS, parse_usfm, validate

# ── Constants ─────────────────────────────────────────────────────────────────
CATALOG_URL = "https://ebible.org/find/"
USFM_DOWNLOAD = "https://ebible.org/Scriptures/{id}_usfm.zip"
REQUEST_DELAY = 1.5  # seconds between requests — be polite
TEMP_DIR = Path("_usfm_temp")
STATE_FILE = Path("scraper_state.json")

HEADERS = {
    "User-Agent": (
        "AfricanBibleAPI/1.0 "
        "(educational non-commercial project; github.com/africanBibleAPI)"
    )
}

# ── African country → ISO 3166-1 alpha-2 ─────────────────────────────────────
AFRICAN_COUNTRY_CODES: dict[str, str] = {
    "Algeria": "DZ",         "Angola": "AO",          "Benin": "BJ",
    "Botswana": "BW",        "Burkina Faso": "BF",     "Burundi": "BI",
    "Cabo Verde": "CV",      "Cape Verde": "CV",       "Cameroon": "CM",
    "Central African Republic": "CF",                  "Chad": "TD",
    "Comoros": "KM",         "Congo": "CG",
    "Congo, Democratic Republic": "CD",
    "Democratic Republic of the Congo": "CD",
    "Cote d'Ivoire": "CI",   "Côte d'Ivoire": "CI",    "Ivory Coast": "CI",
    "Djibouti": "DJ",        "Egypt": "EG",            "Equatorial Guinea": "GQ",
    "Eritrea": "ER",         "Eswatini": "SZ",         "Swaziland": "SZ",
    "Ethiopia": "ET",        "Gabon": "GA",            "Gambia": "GM",
    "Ghana": "GH",           "Guinea": "GN",           "Guinea-Bissau": "GW",
    "Kenya": "KE",           "Lesotho": "LS",          "Liberia": "LR",
    "Libya": "LY",           "Madagascar": "MG",       "Malawi": "MW",
    "Mali": "ML",            "Mauritania": "MR",       "Mauritius": "MU",
    "Morocco": "MA",         "Mozambique": "MZ",       "Namibia": "NA",
    "Niger": "NE",           "Nigeria": "NG",          "Rwanda": "RW",
    "Sao Tome and Principe": "ST",
    "São Tomé and Príncipe": "ST",
    "Senegal": "SN",         "Seychelles": "SC",       "Sierra Leone": "SL",
    "Somalia": "SO",         "South Africa": "ZA",     "South Sudan": "SS",
    "Sudan": "SD",           "Tanzania": "TZ",         "Togo": "TG",
    "Tunisia": "TN",         "Uganda": "UG",           "Zambia": "ZM",
    "Zimbabwe": "ZW",
}

AFRICAN_COUNTRIES: set[str] = set(AFRICAN_COUNTRY_CODES.keys())

# Ordered list for canonical book sorting
BOOK_ORDER = list(BOOK_NAMES.keys())


# ── Scraper state ─────────────────────────────────────────────────────────────
def load_state() -> dict:
    if STATE_FILE.exists():
        return json.loads(STATE_FILE.read_text(encoding="utf-8"))
    return {"completed": [], "failed": {}}


def save_state(state: dict):
    STATE_FILE.write_text(
        json.dumps(state, indent=2, ensure_ascii=False), encoding="utf-8"
    )


# ── Catalog scraping ──────────────────────────────────────────────────────────
def fetch_catalog() -> list[dict]:
    """
    Scrape https://ebible.org/find/ and return all translation entries.

    Returned fields per entry:
      translation_id, country, language_native, language_english,
      title_vernacular, title_english, is_free
    """
    print("Fetching eBible.org catalog…")
    resp = requests.get(CATALOG_URL, headers=HEADERS, timeout=30)
    resp.raise_for_status()

    soup = BeautifulSoup(resp.text, "html.parser")

    # The catalog table is the largest table on the page (1500+ rows).
    # soup.find("table") returns the small header table — pick by row count instead.
    tables = soup.find_all("table")
    if not tables:
        raise RuntimeError(
            "Could not find any table on eBible.org/find/ — "
            "the page structure may have changed."
        )
    table = max(tables, key=lambda t: len(t.find_all("tr")))

    translations = []
    rows = table.find_all("tr")

    for row in rows[1:]:  # skip header row
        cells = row.find_all("td")
        if len(cells) < 5:
            continue

        # Translation ID is in any details.php link (cells 1-4)
        link = row.find("a", href=lambda h: h and "details.php" in h)
        if not link:
            continue
        id_match = re.search(r"[?&]id=([^&\"'\s]+)", link["href"])
        if not id_match:
            continue

        translation_id = id_match.group(1).strip()

        # Free = link has class containing "redist"; restricted rows lack it
        link_classes = " ".join(link.get("class", []))
        is_free = "redist" in link_classes

        texts = [c.get_text(strip=True) for c in cells]

        translations.append({
            "translation_id": translation_id,
            "country":          texts[0],   # Territory
            "language_native":  texts[1],   # Language (native script)
            "language_english": texts[2],   # Language (English name)
            "title_vernacular": texts[3],   # Vernacular title
            "title_english":    texts[4],   # English title
            "is_free":          is_free,
        })

    print(f"  Found {len(translations)} total translations in catalog")
    return translations


def filter_african(
    translations: list[dict], country_filter: str | None = None
) -> list[dict]:
    african = [t for t in translations if t["country"] in AFRICAN_COUNTRIES]
    if country_filter:
        african = [t for t in african
                   if t["country"].lower() == country_filter.lower()]
    label = f" in {country_filter}" if country_filter else ""
    print(f"  {len(african)} African translations{label}")
    return african


# ── USFM Download & Extract ───────────────────────────────────────────────────
def download_and_extract(translation_id: str) -> Path | None:
    """
    Download the USFM zip for a translation and extract to _usfm_temp/{id}/.
    Returns the folder path, or None if no USFM download exists.
    """
    url = USFM_DOWNLOAD.format(id=translation_id)

    try:
        resp = requests.get(url, headers=HEADERS, timeout=120, stream=True)
        if resp.status_code == 404:
            return None
        resp.raise_for_status()

        out_dir = TEMP_DIR / translation_id
        out_dir.mkdir(parents=True, exist_ok=True)

        data = b"".join(resp.iter_content(chunk_size=16_384))
        with zipfile.ZipFile(io.BytesIO(data)) as zf:
            zf.extractall(out_dir)

        return out_dir

    except (requests.RequestException, zipfile.BadZipFile) as exc:
        print(f"  Download error: {exc}")
        return None


# ── MongoDB helpers ───────────────────────────────────────────────────────────
def ensure_indexes(db):
    verses = db["verses"]
    verses.create_index(
        [("translation_id", 1), ("book_code", 1), ("chapter", 1), ("verse", 1)],
        unique=True,
        name="unique_verse",
    )
    verses.create_index([("country", 1)], name="country_idx")
    verses.create_index([("language", 1)], name="language_idx")
    # Text search index — one per collection; covers all translations
    try:
        verses.create_index(
            [("text", "text")],
            name="verse_text_search",
            default_language="none",  # disable stemming — required for non-Latin scripts
        )
    except Exception:
        pass  # index may already exist with different options

    translations = db["translations"]
    translations.create_index([("translation_id", 1)], unique=True, name="tid_unique")
    translations.create_index([("country", 1)], name="country_idx")
    translations.create_index([("language", 1)], name="language_idx")


def import_translation(verses: list[dict], info: dict, db) -> dict:
    """Tag verses with metadata and bulk-upsert into MongoDB."""
    if not verses:
        return {"upserted": 0, "modified": 0}

    translation_name = info.get("title_english") or info.get("title_vernacular", "")
    country_code = AFRICAN_COUNTRY_CODES.get(info["country"], "")

    for v in verses:
        v["translation_id"]   = info["translation_id"]
        v["translation_name"] = translation_name
        v["language"]         = info.get("language_english", "")
        v["language_native"]  = info.get("language_native", "")
        v["country"]          = info["country"]
        v["country_code"]     = country_code
        v["continent"]        = "Africa"

    ops = [
        UpdateOne(
            {
                "translation_id": v["translation_id"],
                "book_code":      v["book_code"],
                "chapter":        v["chapter"],
                "verse":          v["verse"],
            },
            {"$set": v},
            upsert=True,
        )
        for v in verses
    ]
    result = db["verses"].bulk_write(ops, ordered=False)

    # Build sorted books list (canonical Bible order)
    books = sorted(
        {v["book_code"] for v in verses},
        key=lambda b: BOOK_ORDER.index(b) if b in BOOK_ORDER else 999,
    )

    # Upsert translation catalog entry
    translation_doc = {
        "translation_id":  info["translation_id"],
        "name":            translation_name,
        "language":        info.get("language_english", ""),
        "language_native": info.get("language_native", ""),
        "country":         info["country"],
        "country_code":    country_code,
        "continent":       "Africa",
        "total_verses":    len(verses),
        "books":           books,
        "has_ot":          any(v.get("testament") == "OT" for v in verses),
        "has_nt":          any(v.get("testament") == "NT" for v in verses),
        "is_free":         info.get("is_free", True),
        "imported_at":     datetime.now(timezone.utc).isoformat(),
    }
    db["translations"].update_one(
        {"translation_id": info["translation_id"]},
        {"$set": translation_doc},
        upsert=True,
    )

    return {"upserted": result.upserted_count, "modified": result.modified_count}


# ── Pipeline ──────────────────────────────────────────────────────────────────
def run_pipeline(args):
    state = load_state() if args.resume else {"completed": [], "failed": {}}
    completed: set[str] = set(state.get("completed", []))
    failed: dict[str, str] = dict(state.get("failed", {}))

    db = None
    if not args.dry_run:
        client = MongoClient(args.mongo)
        db = client["bible_db"]
        ensure_indexes(db)

    try:
        # 1. Fetch catalog
        all_translations = fetch_catalog()
        time.sleep(REQUEST_DELAY)

        # 2. Filter to Africa (+ optional country)
        african = filter_african(all_translations, args.country)
        candidates = [t for t in african if t["is_free"]]
        print(f"  {len(candidates)} freely redistributable (out of {len(african)} African)")

        if args.limit:
            candidates = candidates[: args.limit]
            print(f"  Limited to {args.limit} translations (--limit flag)")

        # 3. Dry-run: just print the list
        if args.dry_run:
            print("\nDRY RUN — translations that would be processed:\n")
            print(f"  {'ID':<22} {'Country':<22} {'Language':<25} {'Free'}")
            print("  " + "-" * 80)
            for t in candidates:
                done = " [done]" if t["translation_id"] in completed else ""
                print(
                    f"  {t['translation_id']:<22}"
                    f" {t['country']:<22}"
                    f" {t['language_english']:<25}"
                    f" {'yes' if t['is_free'] else 'no'}"
                    f"{done}"
                )
            print(f"\nTotal: {len(candidates)} translations")
            return

        # 4. Download → parse → import
        total = len(candidates)
        success = 0

        for idx, info in enumerate(candidates, 1):
            tid = info["translation_id"]
            lang = info.get("language_english", "?")
            country = info["country"]
            print(f"\n[{idx}/{total}] {tid}  |  {lang}  |  {country}")

            if args.resume and tid in completed:
                print("  Skipped (already imported)")
                success += 1
                continue

            # Download
            time.sleep(REQUEST_DELAY)
            folder = download_and_extract(tid)
            if folder is None:
                print("  No USFM download available — skipping")
                failed[tid] = "no_usfm"
                state["failed"] = failed
                save_state(state)
                continue

            # Find USFM files (may be nested inside a subfolder)
            usfm_files = sorted(folder.rglob("*.usfm")) + sorted(folder.rglob("*.SFM"))
            if not usfm_files:
                print("  No .usfm files found after extraction — skipping")
                failed[tid] = "no_usfm_files"
                state["failed"] = failed
                save_state(state)
                shutil.rmtree(folder, ignore_errors=True)
                continue

            # Parse
            print(f"  Parsing {len(usfm_files)} file(s)…")
            all_verses: list[dict] = []
            for f in usfm_files:
                try:
                    all_verses.extend(parse_usfm(str(f)))
                except Exception as exc:
                    print(f"  Parse error in {f.name}: {exc} — skipping file")
            print(f"  Parsed {len(all_verses)} verses")

            # Validate (log issues but don't abort)
            report = validate(all_verses, tid)
            if report["issues"]:
                print(f"  Validation: {report['status']} / {report['books_found']} books")

            # Import
            stats = import_translation(all_verses, info, db)
            print(f"  Imported — upserted: {stats['upserted']}, modified: {stats['modified']}")

            # Persist state and clean up
            completed.add(tid)
            state["completed"] = list(completed)
            save_state(state)
            success += 1
            shutil.rmtree(folder, ignore_errors=True)

        # 5. Summary
        print(f"\n{'=' * 60}")
        print(f"Finished: {success}/{total} translations imported successfully")
        if failed:
            print(f"Skipped:  {len(failed)} translations (no USFM available)")
            print(f"Details saved in {STATE_FILE}")

    finally:
        if db is not None:
            db.client.close()
        # Remove temp dir if empty
        if TEMP_DIR.exists() and not any(TEMP_DIR.iterdir()):
            TEMP_DIR.rmdir()


# ── CLI ───────────────────────────────────────────────────────────────────────
def main():
    parser = argparse.ArgumentParser(
        description="Scrape eBible.org and import African Bibles into MongoDB"
    )
    parser.add_argument(
        "--mongo", default="mongodb://localhost:27017",
        help="MongoDB connection URI",
    )
    parser.add_argument(
        "--country",
        help="Restrict to one country, e.g. 'Ethiopia' or 'Nigeria'",
    )
    parser.add_argument(
        "--limit", type=int,
        help="Process at most N translations (useful for testing)",
    )
    parser.add_argument(
        "--dry-run", action="store_true",
        help="Print what would be downloaded; do not import anything",
    )
    parser.add_argument(
        "--resume", action="store_true",
        help="Skip translations already recorded as completed in scraper_state.json",
    )
    main_args = parser.parse_args()
    run_pipeline(main_args)


if __name__ == "__main__":
    main()
