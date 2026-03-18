"""
Seed minimal test data into MongoDB for API smoke-testing.
Inserts 2 fake translations with a handful of verses each.

Usage:
    python seed_test_data.py
    python seed_test_data.py --mongo mongodb+srv://...
"""

import argparse
from datetime import datetime, timezone
from pymongo import MongoClient, UpdateOne

TRANSLATIONS = [
    {
        "translation_id":  "amh_test",
        "name":            "Amharic Test Translation",
        "language":        "Amharic",
        "language_native": "አማርኛ",
        "country":         "Ethiopia",
        "country_code":    "ET",
        "continent":       "Africa",
        "is_free":         True,
        "imported_at":     datetime.now(timezone.utc).isoformat(),
    },
    {
        "translation_id":  "orm_test",
        "name":            "Afaan Oromo Test Translation",
        "language":        "Afaan Oromo",
        "language_native": "Oromoo",
        "country":         "Ethiopia",
        "country_code":    "ET",
        "continent":       "Africa",
        "is_free":         True,
        "imported_at":     datetime.now(timezone.utc).isoformat(),
    },
]

VERSES_AMHARIC = [
    # Genesis 1
    {"chapter": 1, "verse": 1, "text": "በመጀመሪያ እግዚአብሔር ሰማይንና ምድርን ፈጠረ።", "book_code": "GEN", "book_name": "Genesis", "testament": "OT"},
    {"chapter": 1, "verse": 2, "text": "ምድርም ባዶና ምናምን-አልባ ነበረች፤ ጨለማም በጥልቁ ላይ ነበረ፤ የእግዚአብሔርም መንፈስ በውኃ ላይ ሰፍፎ ነበር።", "book_code": "GEN", "book_name": "Genesis", "testament": "OT"},
    {"chapter": 1, "verse": 3, "text": "እግዚአብሔርም፡ ብርሃን ይሁን አለ፤ ብርሃንም ሆነ።", "book_code": "GEN", "book_name": "Genesis", "testament": "OT"},
    # John 3
    {"chapter": 3, "verse": 16, "text": "እግዚአብሔር ዓለሙን እንዲሁ ወደደ፥ አንድያ ልጁን እስኪሰጥ ድረስ፤ እርሱን የሚያምን ሁሉ የዘላለም ሕይወት እንዲኖረው እንጂ እንዳይጠፋ።", "book_code": "JHN", "book_name": "John", "testament": "NT"},
    {"chapter": 3, "verse": 17, "text": "እግዚአብሔር ዓለምን ሊፈርድ አይደለም ወደ ዓለም የላከው፤ ነገር ግን ዓለሙ በእርሱ እንዲድን ነው።", "book_code": "JHN", "book_name": "John", "testament": "NT"},
    {"chapter": 3, "verse": 18, "text": "የሚያምን በእርሱ አይፈረድበትም፤ የማያምን ግን ቀድሞ ተፈርዶበታል።", "book_code": "JHN", "book_name": "John", "testament": "NT"},
    # Psalms 23
    {"chapter": 23, "verse": 1, "text": "እግዚአብሔር እረኛዬ ነው፤ አንዳቸውም አያጣኝም።", "book_code": "PSA", "book_name": "Psalms", "testament": "OT"},
    {"chapter": 23, "verse": 2, "text": "በለምለም ሣር ማሣ ያሳድረኛል፤ ወደ ዕረፍት ውኃ ይመራኛል።", "book_code": "PSA", "book_name": "Psalms", "testament": "OT"},
]

VERSES_OROMO = [
    # Genesis 1
    {"chapter": 1, "verse": 1, "text": "Jalqaba Waaqayyo samii fi dachee uume.", "book_code": "GEN", "book_name": "Genesis", "testament": "OT"},
    {"chapter": 1, "verse": 2, "text": "Dacheen garuu duwwaa fi balfa turte; dukkanni galaana irra ture; hafuurri Waaqayyoos bishaan irra haafaa ture.", "book_code": "GEN", "book_name": "Genesis", "testament": "OT"},
    {"chapter": 1, "verse": 3, "text": "Waaqayyo 'ifa haa tahu' jedhe; ifa tahe.", "book_code": "GEN", "book_name": "Genesis", "testament": "OT"},
    # John 3
    {"chapter": 3, "verse": 16, "text": "Waaqayyo addunyaa kana jaalalaan jaalateef, ilma isaa tokkicha kennuuf, amantii isaa irratti kan amanu hundi baduuf osoo hin taane, jireenya bara baraa akka argatuuf.", "book_code": "JHN", "book_name": "John", "testament": "NT"},
    {"chapter": 3, "verse": 17, "text": "Waaqayyo ilma isaa addunyaa itti murteessuuf osoo hin taane, ilma isaan addunyaan ittiin fayyuuf erge.", "book_code": "JHN", "book_name": "John", "testament": "NT"},
    # Psalms 23
    {"chapter": 23, "verse": 1, "text": "Gooftaan tiksee koo, waan tokkollee nanxaxxuu hin qabu.", "book_code": "PSA", "book_name": "Psalms", "testament": "OT"},
    {"chapter": 23, "verse": 2, "text": "Bakka marga magariisaa nabuusa, bishaan nagahaa bira na geessa.", "book_code": "PSA", "book_name": "Psalms", "testament": "OT"},
]

LANG_VERSES = {
    "amh_test": VERSES_AMHARIC,
    "orm_test": VERSES_OROMO,
}


def seed(mongo_uri: str):
    client = MongoClient(mongo_uri)
    db = client["bible_db"]

    for info in TRANSLATIONS:
        tid = info["translation_id"]
        verses_raw = LANG_VERSES[tid]

        verses = [
            {**v,
             "translation_id":   tid,
             "translation_name": info["name"],
             "language":         info["language"],
             "language_native":  info["language_native"],
             "country":          info["country"],
             "country_code":     info["country_code"],
             "continent":        info["continent"],
            }
            for v in verses_raw
        ]

        # Upsert verses
        ops = [
            UpdateOne(
                {"translation_id": v["translation_id"],
                 "book_code": v["book_code"],
                 "chapter": v["chapter"],
                 "verse": v["verse"]},
                {"$set": v},
                upsert=True,
            )
            for v in verses
        ]
        result = db["verses"].bulk_write(ops, ordered=False)

        # Upsert translation metadata
        books = sorted({v["book_code"] for v in verses})
        db["translations"].update_one(
            {"translation_id": tid},
            {"$set": {
                **info,
                "total_verses": len(verses),
                "books": books,
                "has_ot": any(v["testament"] == "OT" for v in verses),
                "has_nt": any(v["testament"] == "NT" for v in verses),
            }},
            upsert=True,
        )

        print(f"  {tid}: {result.upserted_count} inserted, {result.modified_count} updated")

    # Ensure indexes
    verses_col = db["verses"]
    verses_col.create_index(
        [("translation_id", 1), ("book_code", 1), ("chapter", 1), ("verse", 1)],
        unique=True, name="unique_verse",
    )
    verses_col.create_index([("country", 1)], name="country_idx")
    verses_col.create_index([("language", 1)], name="language_idx")
    try:
        verses_col.create_index(
            [("text", "text")], name="verse_text_search", default_language="none"
        )
    except Exception:
        pass

    translations_col = db["translations"]
    translations_col.create_index([("translation_id", 1)], unique=True, name="tid_unique")
    translations_col.create_index([("country", 1)], name="country_idx")

    print("Indexes ensured")
    client.close()


def main():
    parser = argparse.ArgumentParser(description="Seed test data into MongoDB")
    parser.add_argument("--mongo", default="mongodb://localhost:27017")
    args = parser.parse_args()
    print(f"Seeding test data into {args.mongo} ...")
    seed(args.mongo)
    print("Done!")


if __name__ == "__main__":
    main()
