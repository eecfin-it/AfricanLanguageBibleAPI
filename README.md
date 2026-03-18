# African Bible API

A REST API serving Bible translations for **50+ African languages** — Amharic, Afaan Oromo, Tigrinya, Sidama, Yoruba, Swahili, Zulu, Hausa, and more.

Data is scraped automatically from [eBible.org](https://ebible.org) (freely redistributable translations only), stored in MongoDB, and served through a .NET 10 minimal Web API.

---

## Architecture

```
eBible.org catalog (HTML)
    ↓  scraper.py  (Python)
Download USFM zips per translation
    ↓  usfm_parser.py
Parse → verse documents with country / language metadata
    ↓  pymongo bulk upsert
MongoDB  (bible_db.verses  +  bible_db.translations)
    ↓  .NET 10 Web API
REST endpoints with Swagger UI
```

---

## Prerequisites

| Tool | Version | Purpose |
|---|---|---|
| [.NET SDK](https://dotnet.microsoft.com/download) | 10.0+ | Run the Web API |
| [Docker](https://www.docker.com/get-started) | any | Run MongoDB locally |
| [Python](https://python.org) | 3.11+ | Run the scraper |
| `pip install requests beautifulsoup4 pymongo` | — | Scraper dependencies |

---

## Quick Start (Docker Compose)

```bash
# 1. Clone / open the project
cd BibleAPI

# 2. Start MongoDB
docker-compose up -d mongo

# 3. Install Python dependencies
pip install requests beautifulsoup4 pymongo

# 4. Scrape and import a single country to test
python scraper.py --country Ethiopia --limit 2

# 5. Run the API
cd BibleApi
dotnet run

# 6. Open Swagger UI
open http://localhost:5000/swagger
```

---

## Scraper Reference

### `scraper.py`

Automates the full pipeline: catalog → download → parse → MongoDB import.

```bash
# See all African translations without importing anything
python scraper.py --dry-run

# Import all freely redistributable African Bibles
python scraper.py --mongo mongodb://localhost:27017

# Filter to one country
python scraper.py --country Ethiopia
python scraper.py --country Nigeria
python scraper.py --country "South Africa"

# Test with only 3 translations
python scraper.py --limit 3

# Resume after interruption (skips already-imported translations)
python scraper.py --resume

# Combine flags
python scraper.py --country Kenya --limit 5 --resume --mongo "mongodb+srv://user:pass@cluster.mongodb.net"
```

Progress is saved to `scraper_state.json` — safe to stop and `--resume` at any time.

### `usfm_parser.py`

For manually parsing a single USFM file or folder:

```bash
# Parse a single file
python usfm_parser.py --file ./amharic/JHN.usfm --lang amharic

# Parse a folder (one file per book)
python usfm_parser.py --folder ./amharic_usfm --lang amharic

# Validate only (no MongoDB write)
python usfm_parser.py --folder ./oromo_usfm --lang oromo --validate-only

# Save output to JSON
python usfm_parser.py --folder ./tigrinya_usfm --lang tigrinya --json tigrinya.json

# Custom MongoDB URI
python usfm_parser.py --folder ./sidama_usfm --lang sidama --mongo "mongodb+srv://..."
```

---

## API Reference

Base URL: `http://localhost:5000`
Swagger UI: `http://localhost:5000/swagger`

### Catalog Endpoints

#### `GET /api/countries`
Returns all African countries that have imported translations.

```bash
curl http://localhost:5000/api/countries
```

```json
[
  {
    "country": "Ethiopia",
    "countryCode": "ET",
    "translationCount": 6,
    "languages": ["Afaan Oromo", "Amharic", "Sidama", "Tigrinya"]
  }
]
```

---

#### `GET /api/translations`
List translations, optionally filtered by country and/or language.

| Parameter  | Type   | Required | Example      |
|------------|--------|----------|--------------|
| `country`  | string | no       | `Ethiopia`   |
| `language` | string | no       | `Amharic`    |

```bash
# All translations
curl http://localhost:5000/api/translations

# Filter by country
curl "http://localhost:5000/api/translations?country=Ethiopia"

# Filter by language
curl "http://localhost:5000/api/translations?language=Yoruba"
```

```json
[
  {
    "translationId": "amhNTLB",
    "name": "Amharic New Testament",
    "language": "Amharic",
    "languageNative": "አማርኛ",
    "country": "Ethiopia",
    "countryCode": "ET",
    "totalVerses": 7957,
    "books": ["MAT", "MRK", "LUK", "JHN"],
    "hasOT": false,
    "hasNT": true
  }
]
```

---

#### `GET /api/translations/{id}`
Get metadata for one translation.

```bash
curl http://localhost:5000/api/translations/amhNTLB
```

---

#### `GET /api/translations/{id}/books`
List books available in a translation.

```bash
curl http://localhost:5000/api/translations/amhNTLB/books
```

```json
[
  { "bookCode": "MAT", "bookName": "Matthew", "testament": "NT" },
  { "bookCode": "MRK", "bookName": "Mark",    "testament": "NT" }
]
```

---

### Verse Endpoints

All verse endpoints require a `translation` parameter (translation ID from `/api/translations`).
`book` accepts either a 3-letter book code (`JHN`) or a partial name (`John`) — case-insensitive.

#### `GET /api/verse`

| Parameter     | Required | Example   |
|---------------|----------|-----------|
| `translation` | yes      | `amhNTLB` |
| `book`        | yes      | `JHN`     |
| `chapter`     | yes      | `3`       |
| `verse`       | yes      | `16`      |

```bash
curl "http://localhost:5000/api/verse?translation=amhNTLB&book=JHN&chapter=3&verse=16"
```

```json
{
  "translationId": "amhNTLB",
  "translationName": "Amharic New Testament",
  "language": "Amharic",
  "country": "Ethiopia",
  "countryCode": "ET",
  "book": "John",
  "bookCode": "JHN",
  "chapter": 3,
  "verse": 16,
  "text": "እግዚአብሔር ዓለሙን እንዲሁ ወደደ...",
  "testament": "NT"
}
```

---

#### `GET /api/chapter`

| Parameter     | Required | Example   |
|---------------|----------|-----------|
| `translation` | yes      | `amhNTLB` |
| `book`        | yes      | `GEN`     |
| `chapter`     | yes      | `1`       |

```bash
curl "http://localhost:5000/api/chapter?translation=amhNTLB&book=GEN&chapter=1"
```

---

#### `GET /api/verse/range`

| Parameter     | Required | Example   |
|---------------|----------|-----------|
| `translation` | yes      | `amhNTLB` |
| `book`        | yes      | `JHN`     |
| `chapter`     | yes      | `3`       |
| `from`        | yes      | `16`      |
| `to`          | yes      | `21`      |

```bash
curl "http://localhost:5000/api/verse/range?translation=amhNTLB&book=JHN&chapter=3&from=16&to=21"
```

---

### Search

#### `GET /api/search`

Provide exactly one of `translation` or `country`.

| Parameter     | Required | Default | Max  | Description                          |
|---------------|----------|---------|------|--------------------------------------|
| `q`           | yes      | —       | —    | Search term (Unicode supported)      |
| `translation` | one of   | —       | —    | Search within this translation       |
| `country`     | one of   | —       | —    | Search across all translations in country |
| `page`        | no       | `1`     | —    | Page number                          |
| `pageSize`    | no       | `20`    | `100`| Results per page                     |

```bash
# Search in one translation (Ethiopic script)
curl "http://localhost:5000/api/search?translation=amhNTLB&q=ፍቅር"

# Search across all Ethiopia translations
curl "http://localhost:5000/api/search?country=Ethiopia&q=ፍቅር&pageSize=50"

# Search in English / Latin script
curl "http://localhost:5000/api/search?translation=orombt&q=jaalalaa&page=2"
```

```json
{
  "query": "ፍቅር",
  "translation": "amhNTLB",
  "country": null,
  "total": 47,
  "page": 1,
  "pageSize": 20,
  "totalPages": 3,
  "results": [...]
}
```

---

## MongoDB Schema

### `bible_db.verses`

```json
{
  "translation_id":   "amhNTLB",
  "translation_name": "Amharic New Testament",
  "language":         "Amharic",
  "language_native":  "አማርኛ",
  "country":          "Ethiopia",
  "country_code":     "ET",
  "continent":        "Africa",
  "book_code":        "JHN",
  "book_name":        "John",
  "chapter":          3,
  "verse":            16,
  "text":             "...",
  "testament":        "NT"
}
```

### `bible_db.translations`

```json
{
  "translation_id":  "amhNTLB",
  "name":            "Amharic New Testament",
  "language":        "Amharic",
  "language_native": "አማርኛ",
  "country":         "Ethiopia",
  "country_code":    "ET",
  "continent":       "Africa",
  "total_verses":    7957,
  "books":           ["MAT", "MRK", "LUK", "JHN"],
  "has_ot":          false,
  "has_nt":          true,
  "is_free":         true,
  "imported_at":     "2026-03-18T20:00:00Z"
}
```

### Indexes

Created automatically by `scraper.py`:

```js
// verses
db.verses.createIndex({ translation_id:1, book_code:1, chapter:1, verse:1 }, { unique:true })
db.verses.createIndex({ country: 1 })
db.verses.createIndex({ language: 1 })
db.verses.createIndex({ text: "text" }, { default_language: "none" })

// translations
db.translations.createIndex({ translation_id: 1 }, { unique: true })
db.translations.createIndex({ country: 1 })
db.translations.createIndex({ language: 1 })
```

---

## Configuration

### `BibleApi/appsettings.json`

```json
{
  "MongoDB": {
    "ConnectionString": "mongodb://localhost:27017",
    "DatabaseName": "bible_db"
  }
}
```

### Environment variables (Docker / production)

```
MongoDB__ConnectionString=mongodb+srv://user:pass@cluster.mongodb.net
MongoDB__DatabaseName=bible_db
```

---

## Running in Docker

```bash
# Start everything (MongoDB + API)
docker-compose up --build

# API: http://localhost:5000/swagger
# MongoDB: localhost:27017
```

---

## Free Hosting Options

| Platform | Free Tier | Notes |
|---|---|---|
| [Railway](https://railway.app) | $5 credit/month | Easiest .NET deploy |
| [Render](https://render.com) | 750 hrs/month | Free web service |
| [Azure App Service](https://azure.microsoft.com/en-us/products/app-service) | F1 free | Best for .NET |
| [MongoDB Atlas](https://www.mongodb.com/atlas) | 512 MB free | Enough for ~10 languages |

---

## Supported Languages (sample)

| Country | Language | Translation ID |
|---|---|---|
| Ethiopia | Amharic | `amhNTLB` |
| Ethiopia | Afaan Oromo | `orombt` |
| Ethiopia | Tigrinya | `tirNT` |
| Ethiopia | Sidama | `sidNT` |
| Nigeria | Yoruba | `yor` |
| Nigeria | Hausa | `hau` |
| Kenya / Tanzania | Swahili | `swh` |
| South Africa | Zulu | `zul` |
| South Africa | Xhosa | `xho` |
| Ghana | Twi | `twi` |

> Run `python scraper.py --dry-run` to see the full current list from eBible.org.
