using System.Reflection;
using BibleApi.Models;
using BibleApi.Services;
using Microsoft.OpenApi.Models;
using MongoDB.Driver;

var builder = WebApplication.CreateBuilder(args);

// ── MongoDB ────────────────────────────────────────────────────────────────────
var mongoUri = builder.Configuration["MongoDB:ConnectionString"] ?? "mongodb://localhost:27017";
var dbName   = builder.Configuration["MongoDB:DatabaseName"]     ?? "bible_db";

var mongoClient = new MongoClient(mongoUri);
var db = mongoClient.GetDatabase(dbName);

builder.Services.AddSingleton(db.GetCollection<Verse>("verses"));
builder.Services.AddSingleton(db.GetCollection<Translation>("translations"));
builder.Services.AddSingleton<VerseService>();
builder.Services.AddSingleton<TranslationService>();

// ── OpenAPI / Swagger ──────────────────────────────────────────────────────────
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title       = "African Bible API",
        Version     = "v1",
        Description = """
            ## African Language Bible API

            A REST API serving Bible translations for **50+ African languages** across the continent.
            Data is sourced from [eBible.org](https://ebible.org) (freely redistributable translations only)
            and stored in MongoDB for fast verse lookup and full-text search.

            ### Workflow
            1. **Discover** — `GET /api/countries` → pick a country
            2. **Browse** — `GET /api/translations?country=Ethiopia` → pick a translation ID
            3. **Read** — `GET /api/chapter`, `GET /api/verse`, `GET /api/verse/range`
            4. **Search** — `GET /api/search?translation=<id>&q=<term>`

            ### Translation IDs
            Translation IDs (e.g. `amhNTLB`, `orombt`, `tirNT`) come from eBible.org's catalog.
            Always obtain them from `/api/translations` before querying verses.

            ### Supported scripts
            Search (`q` parameter) supports **Unicode** including Ethiopic (Ge'ez), Arabic, and Latin scripts.
            """,
        Contact = new OpenApiContact
        {
            Name = "African Bible API",
            Url  = new Uri("https://github.com/africanBibleAPI"),
        },
        License = new OpenApiLicense
        {
            Name = "Data: CC BY 4.0 (eBible.org) — API: MIT",
            Url  = new Uri("https://creativecommons.org/licenses/by/4.0/"),
        },
    });

    // Include XML doc comments from model summary tags
    var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
    if (File.Exists(xmlPath))
        c.IncludeXmlComments(xmlPath);

    // Enable [SwaggerOperation] / [SwaggerResponse] annotations
    c.EnableAnnotations();

    // Group endpoints alphabetically within each tag
    c.OrderActionsBy(api => api.RelativePath);
});

// ── CORS ───────────────────────────────────────────────────────────────────────
builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy =>
        policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader()));

var app = builder.Build();

app.UseCors();
app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "African Bible API v1");
    c.DocumentTitle  = "African Bible API";
    c.RoutePrefix    = "swagger";
    c.DefaultModelsExpandDepth(2);
    c.DefaultModelExpandDepth(2);
    c.DisplayRequestDuration();
    c.EnableDeepLinking();
});

// Redirect root → swagger
app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();

// ── DTO mappers ────────────────────────────────────────────────────────────────
static VerseDto ToVerseDto(Verse v) => new(
    v.TranslationId, v.TranslationName, v.Language,
    v.Country, v.CountryCode,
    v.BookName, v.BookCode, v.Chapter, v.VerseNumber,
    v.Text, v.Testament
);

static TranslationDto ToTranslationDto(Translation t) => new(
    t.TranslationId, t.Name, t.Language, t.LanguageNative,
    t.Country, t.CountryCode,
    t.TotalVerses, t.Books, t.HasOT, t.HasNT
);

// ════════════════════════════════════════════════════════════════════════════
// TAG: Catalog
// ════════════════════════════════════════════════════════════════════════════

app.MapGet("/api/countries", async (TranslationService svc) =>
    Results.Ok(await svc.GetCountriesAsync()))
    .WithTags("Catalog")
    .WithName("GetCountries")
    .WithSummary("List all countries")
    .WithDescription("""
        Returns every African country that has at least one imported Bible translation,
        along with its ISO country code, total translation count, and the list of
        language names available in that country.

        Use the returned country names as the `country` filter in `GET /api/translations`.
        """)
    .Produces<List<CountryDto>>();

app.MapGet("/api/translations", async (
    TranslationService svc,
    string? country  = null,
    string? language = null) =>
{
    var list = await svc.GetTranslationsAsync(country, language);
    return list.Count > 0
        ? Results.Ok(list.Select(ToTranslationDto))
        : Results.NotFound(new ErrorDto("No translations found for the given filters"));
})
.WithTags("Catalog")
.WithName("GetTranslations")
.WithSummary("List translations (filterable by country / language)")
.WithDescription("""
    Returns all imported translations. Both query parameters are optional and
    support case-insensitive partial matching (regex).

    | Parameter  | Example          | Description                  |
    |------------|------------------|------------------------------|
    | `country`  | `Ethiopia`       | Filter by country name        |
    | `language` | `Amharic`        | Filter by English language name |

    Use the `translationId` from results as the primary key for verse endpoints.
    """)
.Produces<List<TranslationDto>>()
.Produces<ErrorDto>(StatusCodes.Status404NotFound);

app.MapGet("/api/translations/{id}", async (string id, TranslationService svc) =>
{
    var t = await svc.GetTranslationAsync(id);
    return t is not null
        ? Results.Ok(ToTranslationDto(t))
        : Results.NotFound(new ErrorDto($"Translation '{id}' not found"));
})
.WithTags("Catalog")
.WithName("GetTranslation")
.WithSummary("Get one translation by ID")
.WithDescription("""
    Returns the metadata record for a single translation.

    | Parameter | Example    | Description             |
    |-----------|------------|-------------------------|
    | `id`      | `amhNTLB`  | eBible.org translation ID |
    """)
.Produces<TranslationDto>()
.Produces<ErrorDto>(StatusCodes.Status404NotFound);

app.MapGet("/api/translations/{id}/books", async (string id, VerseService svc) =>
{
    var books = await svc.GetBooksAsync(id);
    return books.Count > 0
        ? Results.Ok(books)
        : Results.NotFound(new ErrorDto($"No books found for translation '{id}'"));
})
.WithTags("Catalog")
.WithName("GetTranslationBooks")
.WithSummary("List books available in a translation")
.WithDescription("""
    Returns every Bible book that has at least one verse imported for the given translation.
    Books are returned as `{ bookCode, bookName, testament }` objects sorted by book code.

    Use the `bookCode` (e.g. `GEN`, `JHN`) in verse endpoints.
    """)
.Produces<List<BookDto>>()
.Produces<ErrorDto>(StatusCodes.Status404NotFound);

// ════════════════════════════════════════════════════════════════════════════
// TAG: Verses
// ════════════════════════════════════════════════════════════════════════════

app.MapGet("/api/verse", async (
    string translation, string book, int chapter, int verse,
    VerseService svc) =>
{
    var result = await svc.GetVerseAsync(translation, book, chapter, verse);
    return result is not null
        ? Results.Ok(ToVerseDto(result))
        : Results.NotFound(new ErrorDto($"Verse not found: {book} {chapter}:{verse} in '{translation}'"));
})
.WithTags("Verses")
.WithName("GetVerse")
.WithSummary("Get a single verse")
.WithDescription("""
    Fetches one verse by its precise location.

    | Parameter     | Example     | Description                                     |
    |---------------|-------------|-------------------------------------------------|
    | `translation` | `amhNTLB`   | Translation ID (from `/api/translations`)        |
    | `book`        | `JHN`       | Book code (3-letter) **or** partial book name   |
    | `chapter`     | `3`         | Chapter number                                   |
    | `verse`       | `16`        | Verse number                                     |
    """)
.Produces<VerseDto>()
.Produces<ErrorDto>(StatusCodes.Status404NotFound);

app.MapGet("/api/chapter", async (
    string translation, string book, int chapter,
    VerseService svc) =>
{
    var verses = await svc.GetChapterAsync(translation, book, chapter);
    if (verses.Count == 0)
        return Results.NotFound(new ErrorDto($"Chapter not found: {book} {chapter} in '{translation}'"));

    return Results.Ok(new ChapterDto(
        TranslationId:   translation,
        TranslationName: verses[0].TranslationName,
        Language:        verses[0].Language,
        Country:         verses[0].Country,
        Book:            verses[0].BookName,
        BookCode:        verses[0].BookCode,
        Chapter:         chapter,
        Testament:       verses[0].Testament,
        VerseCount:      verses.Count,
        Verses:          verses.Select(ToVerseDto)
    ));
})
.WithTags("Verses")
.WithName("GetChapter")
.WithSummary("Get all verses in a chapter")
.WithDescription("""
    Returns every verse in a chapter, sorted by verse number, wrapped in a
    chapter-level envelope that includes book and translation metadata.

    | Parameter     | Example     | Description                               |
    |---------------|-------------|-------------------------------------------|
    | `translation` | `amhNTLB`   | Translation ID                            |
    | `book`        | `GEN`       | Book code or partial name (case-insensitive) |
    | `chapter`     | `1`         | Chapter number                            |
    """)
.Produces<ChapterDto>()
.Produces<ErrorDto>(StatusCodes.Status404NotFound);

app.MapGet("/api/verse/range", async (
    string translation, string book, int chapter, int from, int to,
    VerseService svc) =>
{
    if (from > to)
        return Results.BadRequest(new ErrorDto("'from' must be ≤ 'to'"));

    var verses = await svc.GetVerseRangeAsync(translation, book, chapter, from, to);
    return verses.Count > 0
        ? Results.Ok(verses.Select(ToVerseDto))
        : Results.NotFound(new ErrorDto($"No verses found: {book} {chapter}:{from}-{to} in '{translation}'"));
})
.WithTags("Verses")
.WithName("GetVerseRange")
.WithSummary("Get a range of verses (e.g. John 3:16-21)")
.WithDescription("""
    Returns a contiguous range of verses within a single chapter, sorted by verse number.

    | Parameter     | Example     | Description                       |
    |---------------|-------------|-----------------------------------|
    | `translation` | `amhNTLB`   | Translation ID                    |
    | `book`        | `JHN`       | Book code or partial name         |
    | `chapter`     | `3`         | Chapter number                    |
    | `from`        | `16`        | First verse number (inclusive)    |
    | `to`          | `21`        | Last verse number (inclusive)     |
    """)
.Produces<List<VerseDto>>()
.Produces<ErrorDto>(StatusCodes.Status400BadRequest)
.Produces<ErrorDto>(StatusCodes.Status404NotFound);

// ════════════════════════════════════════════════════════════════════════════
// TAG: Search
// ════════════════════════════════════════════════════════════════════════════

app.MapGet("/api/search", async (
    string q,
    VerseService svc,
    string? translation = null,
    string? country     = null,
    int     page        = 1,
    int     pageSize    = 20) =>
{
    if (string.IsNullOrWhiteSpace(q))
        return Results.BadRequest(new ErrorDto("'q' is required"));

    if (string.IsNullOrWhiteSpace(translation) && string.IsNullOrWhiteSpace(country))
        return Results.BadRequest(new ErrorDto(
            "Provide 'translation' to search within one translation, " +
            "or 'country' to search across all translations in a country."));

    page     = Math.Max(1, page);
    pageSize = Math.Clamp(pageSize, 1, 100);

    var (results, total) = await svc.SearchAsync(translation, country, q, page, pageSize);

    return Results.Ok(new SearchResultDto(
        Query:       q,
        Translation: translation,
        Country:     country,
        Total:       total,
        Page:        page,
        PageSize:    pageSize,
        TotalPages:  (int)Math.Ceiling((double)total / pageSize),
        Results:     results.Select(ToVerseDto)
    ));
})
.WithTags("Search")
.WithName("SearchVerses")
.WithSummary("Full-text verse search")
.WithDescription("""
    Case-insensitive search across verse text. Supports **Unicode / Ethiopic / Arabic** scripts.

    Exactly **one** of `translation` or `country` must be provided:

    | Scope        | Parameter     | Example          | Searches…                          |
    |--------------|---------------|------------------|------------------------------------|
    | Single       | `translation` | `amhNTLB`        | Only that translation              |
    | Country-wide | `country`     | `Ethiopia`       | All translations in that country   |

    | Pagination   | Parameter  | Default | Max |
    |--------------|------------|---------|-----|
    |              | `page`     | `1`     | —   |
    |              | `pageSize` | `20`    | `100` |

    **Examples**
    - `?translation=amhNTLB&q=ፍቅር` — search "love" in Amharic NT
    - `?country=Nigeria&q=grace&pageSize=50` — search "grace" across all Nigeria translations
    """)
.Produces<SearchResultDto>()
.Produces<ErrorDto>(StatusCodes.Status400BadRequest);

app.Run();
