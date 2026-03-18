"""
Seed realistic multi-country test data into MongoDB for API demos.
Covers 6 African countries with 10 translations.

Usage:
    python3 seed_test_data.py
    python3 seed_test_data.py --mongo mongodb+srv://...
    python3 seed_test_data.py --reset   # drop existing test data first
"""

import argparse
from datetime import datetime, timezone
from pymongo import MongoClient, UpdateOne

# ── Translation catalog ────────────────────────────────────────────────────────
TRANSLATIONS = [
    # Ethiopia
    {
        "translation_id": "amh_test",  "name": "Amharic Test Bible",
        "language": "Amharic",         "language_native": "አማርኛ",
        "country": "Ethiopia",         "country_code": "ET",
    },
    {
        "translation_id": "orm_test",  "name": "Afaan Oromo Test Bible",
        "language": "Afaan Oromo",     "language_native": "Oromoo",
        "country": "Ethiopia",         "country_code": "ET",
    },
    {
        "translation_id": "tir_test",  "name": "Tigrinya Test Bible",
        "language": "Tigrinya",        "language_native": "ትግርኛ",
        "country": "Ethiopia",         "country_code": "ET",
    },
    # Nigeria
    {
        "translation_id": "yor_test",  "name": "Yoruba Test Bible",
        "language": "Yoruba",          "language_native": "Yorùbá",
        "country": "Nigeria",          "country_code": "NG",
    },
    {
        "translation_id": "hau_test",  "name": "Hausa Test Bible",
        "language": "Hausa",           "language_native": "Hausa",
        "country": "Nigeria",          "country_code": "NG",
    },
    # Kenya / Tanzania
    {
        "translation_id": "swh_test",  "name": "Swahili Test Bible",
        "language": "Swahili",         "language_native": "Kiswahili",
        "country": "Kenya",            "country_code": "KE",
    },
    # South Africa
    {
        "translation_id": "zul_test",  "name": "Zulu Test Bible",
        "language": "Zulu",            "language_native": "isiZulu",
        "country": "South Africa",     "country_code": "ZA",
    },
    {
        "translation_id": "xho_test",  "name": "Xhosa Test Bible",
        "language": "Xhosa",           "language_native": "isiXhosa",
        "country": "South Africa",     "country_code": "ZA",
    },
    # Ghana
    {
        "translation_id": "twi_test",  "name": "Twi Test Bible",
        "language": "Twi",             "language_native": "Twi",
        "country": "Ghana",            "country_code": "GH",
    },
    # Rwanda
    {
        "translation_id": "kin_test",  "name": "Kinyarwanda Test Bible",
        "language": "Kinyarwanda",     "language_native": "Ikinyarwanda",
        "country": "Rwanda",           "country_code": "RW",
    },
]

# ── Verse data per translation ─────────────────────────────────────────────────
VERSES: dict[str, list[dict]] = {

    "amh_test": [
        # Genesis 1
        {"chapter":1,"verse":1,"book_code":"GEN","book_name":"Genesis","testament":"OT",
         "text":"በመጀመሪያ እግዚአብሔር ሰማይንና ምድርን ፈጠረ።"},
        {"chapter":1,"verse":2,"book_code":"GEN","book_name":"Genesis","testament":"OT",
         "text":"ምድርም ባዶና ምናምን-አልባ ነበረች፤ ጨለማም በጥልቁ ላይ ነበረ፤ የእግዚአብሔርም መንፈስ በውኃ ላይ ሰፍፎ ነበር።"},
        {"chapter":1,"verse":3,"book_code":"GEN","book_name":"Genesis","testament":"OT",
         "text":"እግዚአብሔርም፡ ብርሃን ይሁን አለ፤ ብርሃንም ሆነ።"},
        # Psalms 23
        {"chapter":23,"verse":1,"book_code":"PSA","book_name":"Psalms","testament":"OT",
         "text":"እግዚአብሔር እረኛዬ ነው፤ አንዳቸውም አያጣኝም።"},
        {"chapter":23,"verse":2,"book_code":"PSA","book_name":"Psalms","testament":"OT",
         "text":"በለምለም ሣር ማሣ ያሳድረኛል፤ ወደ ዕረፍት ውኃ ይመራኛል።"},
        {"chapter":23,"verse":3,"book_code":"PSA","book_name":"Psalms","testament":"OT",
         "text":"ነፍሴን ይመልሳታል፤ ስሙን ስለ ጽድቅ ወደ ቀጥተኛ መንገድ ይመራኛል።"},
        # John 3
        {"chapter":3,"verse":16,"book_code":"JHN","book_name":"John","testament":"NT",
         "text":"እግዚአብሔር ዓለሙን እንዲሁ ወደደ፥ አንድያ ልጁን እስኪሰጥ ድረስ፤ እርሱን የሚያምን ሁሉ የዘላለም ሕይወት እንዲኖረው እንጂ እንዳይጠፋ።"},
        {"chapter":3,"verse":17,"book_code":"JHN","book_name":"John","testament":"NT",
         "text":"እግዚአብሔር ዓለምን ሊፈርድ አይደለም ወደ ዓለም የላከው፤ ነገር ግን ዓለሙ በእርሱ እንዲድን ነው።"},
        {"chapter":3,"verse":18,"book_code":"JHN","book_name":"John","testament":"NT",
         "text":"የሚያምን በእርሱ አይፈረድበትም፤ የማያምን ግን ቀድሞ ተፈርዶበታል።"},
        # Romans 8
        {"chapter":8,"verse":28,"book_code":"ROM","book_name":"Romans","testament":"NT",
         "text":"እግዚአብሔርን ለሚወዱት ለዓላማውም ለተጠሩት ሁሉ ነገር ለበጎ እንዲሆን እናውቃለን።"},
        {"chapter":8,"verse":38,"book_code":"ROM","book_name":"Romans","testament":"NT",
         "text":"ሞትም ሕይወትም መላእክትም አለቆችም ሥልጣናትም ያሉም የሚመጡም ኃይላትም ቁመትም ጥልቀትም ሌላ ፍጥረትም ከእግዚአብሔር ፍቅር ሊለየን እንደማይቻለው አምናለሁ።"},
    ],

    "orm_test": [
        # Genesis 1
        {"chapter":1,"verse":1,"book_code":"GEN","book_name":"Genesis","testament":"OT",
         "text":"Jalqaba Waaqayyo samii fi dachee uume."},
        {"chapter":1,"verse":2,"book_code":"GEN","book_name":"Genesis","testament":"OT",
         "text":"Dacheen garuu duwwaa fi balfa turte; dukkanni galaana irra ture; hafuurri Waaqayyoos bishaan irra haafaa ture."},
        {"chapter":1,"verse":3,"book_code":"GEN","book_name":"Genesis","testament":"OT",
         "text":"Waaqayyo 'ifa haa tahu' jedhe; ifa tahe."},
        # Psalms 23
        {"chapter":23,"verse":1,"book_code":"PSA","book_name":"Psalms","testament":"OT",
         "text":"Gooftaan tiksee koo dha; nan hanqatuu miti."},
        {"chapter":23,"verse":2,"book_code":"PSA","book_name":"Psalms","testament":"OT",
         "text":"Bakka marga magariisaa nabuusa; bishaan nagahaa bira na geessa."},
        # John 3
        {"chapter":3,"verse":16,"book_code":"JHN","book_name":"John","testament":"NT",
         "text":"Waaqayyo addunyaa kana jaalalaan jaalateef, ilma isaa tokkicha kennuuf, amantii isaa irratti kan amanu hundi baduuf osoo hin taane, jireenya bara baraa akka argatuuf."},
        {"chapter":3,"verse":17,"book_code":"JHN","book_name":"John","testament":"NT",
         "text":"Waaqayyo ilma isaa addunyaa itti murteessuuf osoo hin taane, ilma isaan addunyaan ittiin fayyuuf erge."},
        # Romans 8
        {"chapter":8,"verse":28,"book_code":"ROM","book_name":"Romans","testament":"NT",
         "text":"Waaqayyoon jaalalannaaf, akka kaayyoo isaatti waamamaniif, wantoota hundi gaariif akka ta'u ni beekna."},
    ],

    "tir_test": [
        # Genesis 1
        {"chapter":1,"verse":1,"book_code":"GEN","book_name":"Genesis","testament":"OT",
         "text":"ኣምላኽ ኣብ መጀመርታ ሰማይን ምድርን ፈጠረ።"},
        {"chapter":1,"verse":2,"book_code":"GEN","book_name":"Genesis","testament":"OT",
         "text":"ምድሪ ኸኣ ኣምሳያ የብላን ጨለማ ኸኣ ኣብ ልዕሊ ምስሓቕ ነበረ፤ መንፈስ ኣምላኽ ድማ ኣብ ልዕሊ ማያት ይዝዝ ነበረ።"},
        # John 3
        {"chapter":3,"verse":16,"book_code":"JHN","book_name":"John","testament":"NT",
         "text":"ኣምላኽ ንዓለም ከምዚ ኣፍቅሮ፡ ንሱ ዝኣምን ዂሉ ናይ ዘለኣለም ህይወት ከምዝረክብ ድኣ እምበር ከይጠፍእ ንኸምኡ ዜላዓለሙ ወዱ ሂቡ።"},
        # Psalms 23
        {"chapter":23,"verse":1,"book_code":"PSA","book_name":"Psalms","testament":"OT",
         "text":"እግዚኣብሔር ጓሳይ ዩ፤ ዝጎደለኒ ነገር የልቦን።"},
    ],

    "yor_test": [
        # Genesis 1
        {"chapter":1,"verse":1,"book_code":"GEN","book_name":"Genesis","testament":"OT",
         "text":"Ní ìbẹ̀rẹ̀ Ọlọ́run dá ọ̀run àti ilẹ̀."},
        {"chapter":1,"verse":2,"book_code":"GEN","book_name":"Genesis","testament":"OT",
         "text":"Ilẹ̀ sì jẹ́ aṣálẹ̀ àti òfo, òkùnkùn sì wà lórí ojú ìsọdọ̀mọlẹ̀; Ẹ̀mí Ọlọ́run sì ń fò lórí omi."},
        {"chapter":1,"verse":3,"book_code":"GEN","book_name":"Genesis","testament":"OT",
         "text":"Ọlọ́run sì wí pé, Ìmọ́lẹ̀ máa jẹ́; ìmọ́lẹ̀ sì jẹ́."},
        # John 3
        {"chapter":3,"verse":16,"book_code":"JHN","book_name":"John","testament":"NT",
         "text":"Nítorí Ọlọ́run fẹ́ràn ayé tó tó, tó fi Ọmọ rẹ̀ ẹyọkan fún, kí ẹnikẹ́ni tó bá gbàgbọ́ nínú rẹ̀ má sọnù, ṣùgbọ́n kó ní ìyè àìnípẹ̀kun."},
        {"chapter":3,"verse":17,"book_code":"JHN","book_name":"John","testament":"NT",
         "text":"Nítorí Ọlọ́run kò rán Ọmọ rẹ̀ wá sí ayé láti dájọ́ ayé; ṣùgbọ́n kí a lè gbà ayé là nípasẹ̀ rẹ̀."},
        # Psalms 23
        {"chapter":23,"verse":1,"book_code":"PSA","book_name":"Psalms","testament":"OT",
         "text":"Olúwa ni ọlọ́jọ́ mi; Ìbéèrè mi kì yóò sí."},
        {"chapter":23,"verse":2,"book_code":"PSA","book_name":"Psalms","testament":"OT",
         "text":"Ó mú mi lálè iná aládùn joko; Ó mú mi lọ sọ́dọ̀ omi ìsinmi."},
    ],

    "hau_test": [
        # Genesis 1
        {"chapter":1,"verse":1,"book_code":"GEN","book_name":"Genesis","testament":"OT",
         "text":"A farkon Allah ya halicci sama da ƙasa."},
        {"chapter":1,"verse":2,"book_code":"GEN","book_name":"Genesis","testament":"OT",
         "text":"Ƙasa kuwa tana wofi ne, babu komi a cikinta, duhu kuma yana kan zurfi; Ruhun Allah yana kewayawa a kan ruwa."},
        # John 3
        {"chapter":3,"verse":16,"book_code":"JHN","book_name":"John","testament":"NT",
         "text":"Gama Allah ya so duniya haka, ya ba da ɗansa ɗaya ne kawai, domin duk wanda ya gaskata da shi kada ya hallaka, sai dai ya sami rai na har abada."},
        # Psalms 23
        {"chapter":23,"verse":1,"book_code":"PSA","book_name":"Psalms","testament":"OT",
         "text":"Ubangiji makiyayina ne; Ba ni da kome."},
    ],

    "swh_test": [
        # Genesis 1
        {"chapter":1,"verse":1,"book_code":"GEN","book_name":"Genesis","testament":"OT",
         "text":"Hapo mwanzo Mungu aliziumba mbingu na nchi."},
        {"chapter":1,"verse":2,"book_code":"GEN","book_name":"Genesis","testament":"OT",
         "text":"Nchi ilikuwa ukiwa, wazi, na giza lilikuwa juu ya uso wa kilindi; na Roho ya Mungu ilikuwa ikiangalia juu ya uso wa maji."},
        {"chapter":1,"verse":3,"book_code":"GEN","book_name":"Genesis","testament":"OT",
         "text":"Mungu akasema, Nuru iwe; nayo nuru ikawa."},
        # John 3
        {"chapter":3,"verse":16,"book_code":"JHN","book_name":"John","testament":"NT",
         "text":"Kwa maana Mungu aliupenda ulimwengu kiasi kwamba alimtoa Mwanawe wa pekee, ili kila mtu amwaminiye asipotee, bali awe na uzima wa milele."},
        {"chapter":3,"verse":17,"book_code":"JHN","book_name":"John","testament":"NT",
         "text":"Kwa maana Mungu hakumtuma Mwanawe ulimwenguni ili ahukumu ulimwengu, bali ili ulimwengu upate wokovu kwa yeye."},
        # Psalms 23
        {"chapter":23,"verse":1,"book_code":"PSA","book_name":"Psalms","testament":"OT",
         "text":"Bwana ni mchungaji wangu; Sitapungukiwa na kitu cho chote."},
        {"chapter":23,"verse":2,"book_code":"PSA","book_name":"Psalms","testament":"OT",
         "text":"Hunilaza katika malisho ya kijani kibichi; Huniongoza karibu na maji ya utulivu."},
    ],

    "zul_test": [
        # Genesis 1
        {"chapter":1,"verse":1,"book_code":"GEN","book_name":"Genesis","testament":"OT",
         "text":"Ekuqaleni uNkulunkulu wadala izulu nomhlaba."},
        {"chapter":1,"verse":2,"book_code":"GEN","book_name":"Genesis","testament":"OT",
         "text":"Umhlaba wawungenawo umfanekiso futhi wawungenalutho, ubumnyama bukhona phezu kokujula; uMoya kaNkulunkulu waphepheza phezu kwamanzi."},
        # John 3
        {"chapter":3,"verse":16,"book_code":"JHN","book_name":"John","testament":"NT",
         "text":"Ngoba uNkulunkulu walithanda izwe ngaleyo ndlela, waze wanikela ngeNdodana yakhe eyizelwe yodwa, ukuze wonke umuntu okholwa yiyo angabhubhi, kodwa abe nokuphila okuphakade."},
        # Psalms 23
        {"chapter":23,"verse":1,"book_code":"PSA","book_name":"Psalms","testament":"OT",
         "text":"UJehova ungumalusi wami; Angisweli lutho."},
    ],

    "xho_test": [
        # Genesis 1
        {"chapter":1,"verse":1,"book_code":"GEN","book_name":"Genesis","testament":"OT",
         "text":"Ekuqaleni uThixo wadala izulu nomhlaba."},
        # John 3
        {"chapter":3,"verse":16,"book_code":"JHN","book_name":"John","testament":"NT",
         "text":"Kuba uThixo walithanda ngolo hlobo ihlabathi, wada wanikela ngoNyana wakhe okuphela kwakhe, ukuze bonke abo bakholwayo kuye bangabhubhi, koko babe nobomi obungunaphakade."},
        # Psalms 23
        {"chapter":23,"verse":1,"book_code":"PSA","book_name":"Psalms","testament":"OT",
         "text":"UYehova ungumalusi wam; andisweli nto."},
        {"chapter":23,"verse":2,"book_code":"PSA","book_name":"Psalms","testament":"OT",
         "text":"Undilalisa ebaleni lemfuyo eluhlaza; Ukhokela emanzini okuphumla."},
    ],

    "twi_test": [
        # Genesis 1
        {"chapter":1,"verse":1,"book_code":"GEN","book_name":"Genesis","testament":"OT",
         "text":"Bere a ade hyee n'akyiri no, Onyankopɔn yii ɔsoro ne asase."},
        {"chapter":1,"verse":2,"book_code":"GEN","book_name":"Genesis","testament":"OT",
         "text":"Na asase no yɛ nwunwuo a emu nni hwee; owia nso hyɛɛ nsu ano so; na Onyankopɔn Honhom no pɔw hyɛɛ nsu no so."},
        # John 3
        {"chapter":3,"verse":16,"book_code":"JHN","book_name":"John","testament":"NT",
         "text":"Efisɛ Onyankopɔn dɔɔ wiase saa na ɔde ne Ba a ɔwoo no kor no maa wiase, sɛ obiara a ɔgye no di no annwu, na onya nkwa a enni awiei."},
        # Psalms 23
        {"chapter":23,"verse":1,"book_code":"PSA","book_name":"Psalms","testament":"OT",
         "text":"Awurade yɛ me hwɛfo; mihia biribiara mma."},
    ],

    "kin_test": [
        # Genesis 1
        {"chapter":1,"verse":1,"book_code":"GEN","book_name":"Genesis","testament":"OT",
         "text":"Mu ntangiriro Imana yaremye ijuru n'isi."},
        {"chapter":1,"verse":2,"book_code":"GEN","book_name":"Genesis","testament":"OT",
         "text":"Isi yari isanzwe kandi nta kintu na kimwe cyari kiyigize; umwotsi ukirinda hejuru y'inyanja irimo; Umwuka w'Imana urambagirana hejuru y'amazi."},
        # John 3
        {"chapter":3,"verse":16,"book_code":"JHN","book_name":"John","testament":"NT",
         "text":"Kuko Imana yakunze abari mu isi cyane, mbere itanga Umwana wayo w'ikinege, kugira ngo umwizera wese ntarimbuke, ahubwo abeho iteka ryose."},
        # Psalms 23
        {"chapter":23,"verse":1,"book_code":"PSA","book_name":"Psalms","testament":"OT",
         "text":"Uhoraho ni we mushumba wanjye; nzabura nta kintu."},
        {"chapter":23,"verse":2,"book_code":"PSA","book_name":"Psalms","testament":"OT",
         "text":"Arafukamisha mu gasozi k'ubwatsi bwisi; aranyereka inzira y'amazi y'amahoro."},
    ],
}


# ── Import ─────────────────────────────────────────────────────────────────────
def seed(mongo_uri: str, reset: bool = False):
    client = MongoClient(mongo_uri)
    db = client["bible_db"]

    if reset:
        ids = [t["translation_id"] for t in TRANSLATIONS]
        db["verses"].delete_many({"translation_id": {"$in": ids}})
        db["translations"].delete_many({"translation_id": {"$in": ids}})
        print(f"  Reset: removed test data for {len(ids)} translations")

    for info in TRANSLATIONS:
        tid = info["translation_id"]
        verses_raw = VERSES.get(tid, [])

        verses = [
            {**v,
             "translation_id":   tid,
             "translation_name": info["name"],
             "language":         info["language"],
             "language_native":  info["language_native"],
             "country":          info["country"],
             "country_code":     info["country_code"],
             "continent":        "Africa",
            }
            for v in verses_raw
        ]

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

        books = sorted({v["book_code"] for v in verses})
        db["translations"].update_one(
            {"translation_id": tid},
            {"$set": {
                **info,
                "continent":     "Africa",
                "is_free":       True,
                "total_verses":  len(verses),
                "books":         books,
                "has_ot":        any(v["testament"] == "OT" for v in verses),
                "has_nt":        any(v["testament"] == "NT" for v in verses),
                "imported_at":   datetime.now(timezone.utc).isoformat(),
            }},
            upsert=True,
        )
        print(f"  {tid:<12} {info['country']:<15} {info['language']:<15} "
              f"{result.upserted_count} inserted, {result.modified_count} updated")

    # Ensure indexes
    v_col = db["verses"]
    v_col.create_index(
        [("translation_id", 1), ("book_code", 1), ("chapter", 1), ("verse", 1)],
        unique=True, name="unique_verse",
    )
    v_col.create_index([("country", 1)], name="country_idx")
    v_col.create_index([("language", 1)], name="language_idx")
    try:
        v_col.create_index(
            [("text", "text")], name="verse_text_search", default_language="none"
        )
    except Exception:
        pass

    t_col = db["translations"]
    t_col.create_index([("translation_id", 1)], unique=True, name="tid_unique")
    t_col.create_index([("country", 1)], name="country_idx")
    print("  Indexes OK")
    client.close()


def main():
    parser = argparse.ArgumentParser(description="Seed multi-country test data")
    parser.add_argument("--mongo", default="mongodb://localhost:27017")
    parser.add_argument("--reset", action="store_true",
                        help="Drop existing test translations before seeding")
    args = parser.parse_args()
    print(f"Seeding {len(TRANSLATIONS)} translations across "
          f"{len({t['country'] for t in TRANSLATIONS})} countries...\n")
    seed(args.mongo, args.reset)
    print("\nDone!")


if __name__ == "__main__":
    main()
