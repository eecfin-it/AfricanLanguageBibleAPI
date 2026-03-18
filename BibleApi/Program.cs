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
            Data sourced from [eBible.org](https://ebible.org) (freely redistributable translations only).

            ### Every response is wrapped in a standard envelope
            ```json
            {
              "data":       <object | array>,
              "count":      <items in this page>,
              "total":      <total items matching the query>,
              "page":       <current page (1-based)>,
              "pageSize":   <max items per page>,
              "totalPages": <ceil(total / pageSize)>
            }
            ```

            ### Workflow
            1. **Discover** — `GET /api/countries` → pick a country
            2. **Browse** — `GET /api/translations?country=Ethiopia` → pick a `translationId`
            3. **Read** — `GET /api/chapter`, `GET /api/verse`, `GET /api/verse/range`
            4. **Search** — `GET /api/search?translation=<id>&q=<term>`
            """,
        Contact = new OpenApiContact { Name = "African Bible API" },
        License = new OpenApiLicense
        {
            Name = "Data: CC BY 4.0 (eBible.org) — API: MIT",
            Url  = new Uri("https://creativecommons.org/licenses/by/4.0/"),
        },
    });

    var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
    if (File.Exists(xmlPath)) c.IncludeXmlComments(xmlPath);

    c.EnableAnnotations();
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
    c.DocumentTitle = "African Bible API";
    c.DefaultModelsExpandDepth(2);
    c.DisplayRequestDuration();
    c.EnableDeepLinking();
});

app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();

// ── Response helpers ───────────────────────────────────────────────────────────

// Paginated list
static ApiResponse<List<T>> Paged<T>(List<T> items, long total, int page, int pageSize) =>
    new(items, items.Count, total, page, pageSize,
        pageSize > 0 ? (int)Math.Ceiling((double)total / pageSize) : 1);

// Single item
static ApiResponse<T> Single<T>(T item) => new(item, 1, 1, 1, 1, 1);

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
    t.TotalVerses, t.Books, t.HasOT, t.HasNT,
    Scope: (t.HasOT, t.HasNT) switch
    {
        (true,  true)  => "Full Bible",
        (false, true)  => "New Testament Only",
        (true,  false) => "Old Testament Only",
        _              => "Unknown",
    }
);

// ════════════════════════════════════════════════════════════════════════════
// CATALOG — countries
// ════════════════════════════════════════════════════════════════════════════

app.MapGet("/api/countries", async (
    TranslationService svc,
    int page     = 1,
    int pageSize = 50) =>
{
    page     = Math.Max(1, page);
    pageSize = Math.Clamp(pageSize, 1, 100);
    var (items, total) = await svc.GetCountriesAsync(page, pageSize);
    return Results.Ok(Paged(items, total, page, pageSize));
})
.WithTags("Catalog")
.WithName("GetCountries")
.WithSummary("List countries with imported Bibles")
.WithDescription("""
    Returns only African countries that have **at least one Bible translation imported**.
    Sorted alphabetically. Supports pagination.

    | Parameter  | Default | Description         |
    |------------|---------|---------------------|
    | `page`     | `1`     | Page number          |
    | `pageSize` | `50`    | Results per page (max 100) |
    """)
.Produces<ApiResponse<List<CountryDto>>>();

// ════════════════════════════════════════════════════════════════════════════
// CATALOG — languages
// ════════════════════════════════════════════════════════════════════════════

app.MapGet("/api/languages", async (
    TranslationService svc,
    string? country  = null,
    int     page     = 1,
    int     pageSize = 50) =>
{
    page     = Math.Max(1, page);
    pageSize = Math.Clamp(pageSize, 1, 100);
    var (items, total) = await svc.GetLanguagesAsync(country, page, pageSize);
    return Results.Ok(Paged(items, total, page, pageSize));
})
.WithTags("Catalog")
.WithName("GetLanguages")
.WithSummary("List all languages, optionally filtered by country")
.WithDescription("""
    Returns every language that has at least one imported Bible translation,
    grouped with its available translations. Optionally filter to one country.

    | Parameter  | Example    | Description                        |
    |------------|------------|------------------------------------|
    | `country`  | `Ethiopia` | Filter to one country (optional)   |
    | `page`     | `1`        | Page number                        |
    | `pageSize` | `50`       | Results per page (max 100)         |
    """)
.Produces<ApiResponse<List<LanguageDto>>>();

// ════════════════════════════════════════════════════════════════════════════
// CATALOG — translations
// ════════════════════════════════════════════════════════════════════════════

app.MapGet("/api/translations", async (
    TranslationService svc,
    string? country   = null,
    string? language  = null,
    string? testament = null,
    int     page      = 1,
    int     pageSize  = 20) =>
{
    page     = Math.Max(1, page);
    pageSize = Math.Clamp(pageSize, 1, 100);
    var (items, total) = await svc.GetTranslationsAsync(country, language, testament, page, pageSize);

    return total > 0
        ? Results.Ok(Paged(items.Select(ToTranslationDto).ToList(), total, page, pageSize))
        : Results.NotFound(new ErrorDto("No translations found for the given filters"));
})
.WithTags("Catalog")
.WithName("GetTranslations")
.WithSummary("List translations (filterable by country / language / testament scope)")
.WithDescription("""
    Returns imported translations. All filters are optional and case-insensitive.

    | Parameter   | Example            | Description                                      |
    |-------------|--------------------|--------------------------------------------------|
    | `country`   | `Ethiopia`         | Filter by country name                           |
    | `language`  | `Amharic`          | Filter by language name                          |
    | `testament` | `full bible`       | `full bible`, `new testament`, or `old testament`|
    | `page`      | `1`                | Page number                                      |
    | `pageSize`  | `20`               | Results per page (max 100)                       |
    """)
.Produces<ApiResponse<List<TranslationDto>>>()
.Produces<ErrorDto>(StatusCodes.Status404NotFound);

app.MapGet("/api/translations/{id}", async (string id, TranslationService svc) =>
{
    var t = await svc.GetTranslationAsync(id);
    return t is not null
        ? Results.Ok(Single(ToTranslationDto(t)))
        : Results.NotFound(new ErrorDto($"Translation '{id}' not found"));
})
.WithTags("Catalog")
.WithName("GetTranslation")
.WithSummary("Get one translation by ID")
.WithDescription("""
    | Parameter | Example    | Description               |
    |-----------|------------|---------------------------|
    | `id`      | `amhNTLB`  | eBible.org translation ID  |
    """)
.Produces<ApiResponse<TranslationDto>>()
.Produces<ErrorDto>(StatusCodes.Status404NotFound);

app.MapGet("/api/translations/{id}/books", async (
    string id,
    VerseService svc,
    int page     = 1,
    int pageSize = 66) =>
{
    page     = Math.Max(1, page);
    pageSize = Math.Clamp(pageSize, 1, 66);
    var (items, total) = await svc.GetBooksAsync(id, page, pageSize);

    return total > 0
        ? Results.Ok(Paged(items, total, page, pageSize))
        : Results.NotFound(new ErrorDto($"No books found for translation '{id}'"));
})
.WithTags("Catalog")
.WithName("GetTranslationBooks")
.WithSummary("List books available in a translation")
.WithDescription("""
    Returns every Bible book that has imported verses for the given translation,
    sorted by book code.

    | Parameter  | Default | Description        |
    |------------|---------|--------------------|
    | `page`     | `1`     | Page number         |
    | `pageSize` | `66`    | Results per page    |
    """)
.Produces<ApiResponse<List<BookDto>>>()
.Produces<ErrorDto>(StatusCodes.Status404NotFound);

// ════════════════════════════════════════════════════════════════════════════
// VERSES
// ════════════════════════════════════════════════════════════════════════════

app.MapGet("/api/verse", async (
    string translation, string book, int chapter, int verse,
    VerseService svc) =>
{
    var result = await svc.GetVerseAsync(translation, book, chapter, verse);
    return result is not null
        ? Results.Ok(Single(ToVerseDto(result)))
        : Results.NotFound(new ErrorDto(
            $"Verse not found: {book} {chapter}:{verse} in '{translation}'"));
})
.WithTags("Verses")
.WithName("GetVerse")
.WithSummary("Get a single verse")
.WithDescription("""
    | Parameter     | Example     | Description                                    |
    |---------------|-------------|------------------------------------------------|
    | `translation` | `amhNTLB`   | Translation ID (from `/api/translations`)       |
    | `book`        | `JHN`       | 3-letter book code **or** partial name         |
    | `chapter`     | `3`         | Chapter number                                  |
    | `verse`       | `16`        | Verse number                                    |
    """)
.Produces<ApiResponse<VerseDto>>()
.Produces<ErrorDto>(StatusCodes.Status404NotFound);

app.MapGet("/api/chapter", async (
    string translation, string book, int chapter,
    VerseService svc) =>
{
    var (verses, total) = await svc.GetChapterAsync(translation, book, chapter);
    if (verses.Count == 0)
        return Results.NotFound(new ErrorDto(
            $"Chapter not found: {book} {chapter} in '{translation}'"));

    var dto = new ChapterDto(
        TranslationId:   translation,
        TranslationName: verses[0].TranslationName,
        Language:        verses[0].Language,
        Country:         verses[0].Country,
        Book:            verses[0].BookName,
        BookCode:        verses[0].BookCode,
        Chapter:         chapter,
        Testament:       verses[0].Testament,
        Verses:          verses.Select(ToVerseDto).ToList()
    );

    return Results.Ok(new ApiResponse<ChapterDto>(
        dto, verses.Count, total, 1, verses.Count, 1));
})
.WithTags("Verses")
.WithName("GetChapter")
.WithSummary("Get all verses in a chapter")
.WithDescription("""
    | Parameter     | Example     | Description                                |
    |---------------|-------------|--------------------------------------------|
    | `translation` | `amhNTLB`   | Translation ID                             |
    | `book`        | `GEN`       | Book code or partial name (case-insensitive)|
    | `chapter`     | `1`         | Chapter number                             |
    """)
.Produces<ApiResponse<ChapterDto>>()
.Produces<ErrorDto>(StatusCodes.Status404NotFound);

app.MapGet("/api/verse/range", async (
    string translation, string book, int chapter, int from, int to,
    VerseService svc) =>
{
    if (from > to)
        return Results.BadRequest(new ErrorDto("'from' must be ≤ 'to'"));

    var (verses, total) = await svc.GetVerseRangeAsync(translation, book, chapter, from, to);
    return verses.Count > 0
        ? Results.Ok(Paged(verses.Select(ToVerseDto).ToList(), total, 1, verses.Count))
        : Results.NotFound(new ErrorDto(
            $"No verses found: {book} {chapter}:{from}-{to} in '{translation}'"));
})
.WithTags("Verses")
.WithName("GetVerseRange")
.WithSummary("Get a range of verses (e.g. John 3:16-21)")
.WithDescription("""
    | Parameter     | Example   | Description                    |
    |---------------|-----------|--------------------------------|
    | `translation` | `amhNTLB` | Translation ID                 |
    | `book`        | `JHN`     | Book code or partial name      |
    | `chapter`     | `3`       | Chapter number                 |
    | `from`        | `16`      | First verse number (inclusive) |
    | `to`          | `21`      | Last verse number (inclusive)  |
    """)
.Produces<ApiResponse<List<VerseDto>>>()
.Produces<ErrorDto>(StatusCodes.Status400BadRequest)
.Produces<ErrorDto>(StatusCodes.Status404NotFound);

// ════════════════════════════════════════════════════════════════════════════
// BIBLE LOOKUP — by reference + language/country (no translation ID needed)
// ════════════════════════════════════════════════════════════════════════════

app.MapGet("/api/bible", async (
    string  book,
    int     chapter,
    VerseService svc,
    int?    verse    = null,
    int?    from     = null,
    int?    to       = null,
    string? language = null,
    string? country  = null,
    int     page     = 1,
    int     pageSize = 20) =>
{
    if (string.IsNullOrWhiteSpace(language) && string.IsNullOrWhiteSpace(country))
        return Results.BadRequest(new ErrorDto(
            "Provide at least 'language' or 'country' to scope the lookup."));

    if (from.HasValue != to.HasValue)
        return Results.BadRequest(new ErrorDto("Provide both 'from' and 'to' for a verse range."));

    if (from.HasValue && to.HasValue && from.Value > to.Value)
        return Results.BadRequest(new ErrorDto("'from' must be ≤ 'to'"));

    page     = Math.Max(1, page);
    pageSize = Math.Clamp(pageSize, 1, 100);

    var (items, total) = await svc.LookupAsync(
        book, chapter, verse, from, to, language, country, page, pageSize);

    return total > 0
        ? Results.Ok(Paged(items, total, page, pageSize))
        : Results.NotFound(new ErrorDto(
            $"No verses found for {book} {chapter}" +
            (verse.HasValue ? $":{verse}" : "") +
            (from.HasValue  ? $":{from}-{to}" : "") +
            (!string.IsNullOrWhiteSpace(language) ? $" in {language}" : "") +
            (!string.IsNullOrWhiteSpace(country)  ? $" ({country})"   : "")));
})
.WithTags("Bible Lookup")
.WithName("LookupVerses")
.WithSummary("Look up a verse, range, or chapter by reference across languages")
.WithDescription("""
    Find verses by Bible reference without needing a translation ID.
    Scope results by language name and/or country.

    | Parameter  | Example          | Description                                   |
    |------------|------------------|-----------------------------------------------|
    | `book`     | `John` or `JHN`  | Book name or 3-letter code (required)         |
    | `chapter`  | `4`              | Chapter number (required)                     |
    | `verse`    | `5`              | Single verse — omit for full chapter          |
    | `from`     | `1`              | Start of verse range (use with `to`)          |
    | `to`       | `5`              | End of verse range (use with `from`)          |
    | `language` | `Amharic`        | Filter by language name                       |
    | `country`  | `Ethiopia`       | Filter by country name                        |
    | `page`     | `1`              | Page number                                   |
    | `pageSize` | `20`             | Results per page (max 100)                    |

    **Examples**
    - Single verse across all Amharic translations: `?book=John&chapter=4&verse=5&language=Amharic`
    - Verse range in Ethiopia: `?book=John&chapter=4&from=1&to=5&country=Ethiopia`
    - Full chapter in Yoruba: `?book=Genesis&chapter=1&language=Yoruba`
    """)
.Produces<ApiResponse<List<BiblePassageDto>>>()
.Produces<ErrorDto>(StatusCodes.Status400BadRequest)
.Produces<ErrorDto>(StatusCodes.Status404NotFound);

// ════════════════════════════════════════════════════════════════════════════
// SEARCH
// ════════════════════════════════════════════════════════════════════════════

app.MapGet("/api/search", async (
    string? q,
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

    var (items, total) = await svc.SearchAsync(translation, country, q, page, pageSize);

    return Results.Ok(Paged(items.Select(ToVerseDto).ToList(), total, page, pageSize));
})
.WithTags("Search")
.WithName("SearchVerses")
.WithSummary("Full-text verse search")
.WithDescription("""
    Case-insensitive search. Supports **Unicode / Ethiopic / Arabic** scripts.
    Scope to one translation **or** all translations in a country.

    | Parameter     | Example       | Description                              |
    |---------------|---------------|------------------------------------------|
    | `q`           | `ፍቅር`         | Search term (required)                   |
    | `translation` | `amhNTLB`     | Scope: search this translation only      |
    | `country`     | `Ethiopia`    | Scope: search all translations in country|
    | `page`        | `1`           | Page number                              |
    | `pageSize`    | `20`          | Results per page (max 100)               |
    """)
.Produces<ApiResponse<List<VerseDto>>>()
.Produces<ErrorDto>(StatusCodes.Status400BadRequest);

app.Run();
