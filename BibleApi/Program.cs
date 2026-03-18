using BibleApi.Models;
using BibleApi.Services;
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
    c.SwaggerDoc("v1", new()
    {
        Title       = "African Bible API",
        Version     = "v1",
        Description = "REST API for African language Bible translations. "
                    + "Data sourced from eBible.org (freely redistributable translations only).",
    });
});

// ── CORS ───────────────────────────────────────────────────────────────────────
builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy =>
        policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader()));

var app = builder.Build();

app.UseCors();
app.UseSwagger();
app.UseSwaggerUI(c =>
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "African Bible API v1"));

// ── Shared DTO mappers ─────────────────────────────────────────────────────────
static object ToVerseDto(Verse v) => new
{
    translationId   = v.TranslationId,
    translationName = v.TranslationName,
    language        = v.Language,
    country         = v.Country,
    countryCode     = v.CountryCode,
    book            = v.BookName,
    bookCode        = v.BookCode,
    chapter         = v.Chapter,
    verse           = v.VerseNumber,
    text            = v.Text,
    testament       = v.Testament,
};

static object ToTranslationDto(Translation t) => new
{
    translationId   = t.TranslationId,
    name            = t.Name,
    language        = t.Language,
    languageNative  = t.LanguageNative,
    country         = t.Country,
    countryCode     = t.CountryCode,
    totalVerses     = t.TotalVerses,
    books           = t.Books,
    hasOT           = t.HasOT,
    hasNT           = t.HasNT,
};

// ════════════════════════════════════════════════════════════════════════════
// CATALOG ENDPOINTS
// ════════════════════════════════════════════════════════════════════════════

// GET /api/countries
// → [{country, countryCode, translationCount, languages:[...]}]
app.MapGet("/api/countries", async (TranslationService svc) =>
    Results.Ok(await svc.GetCountriesAsync()))
    .WithName("GetCountries")
    .WithSummary("List all African countries that have Bible translations, with language list");

// GET /api/translations?country=Ethiopia&language=Amharic
// → [Translation]  (both params optional)
app.MapGet("/api/translations", async (
    TranslationService svc,
    string? country  = null,
    string? language = null) =>
{
    var list = await svc.GetTranslationsAsync(country, language);
    return list.Count > 0
        ? Results.Ok(list.Select(ToTranslationDto))
        : Results.NotFound(new { error = "No translations found for the given filters" });
})
.WithName("GetTranslations")
.WithSummary("List translations — filter by country and/or language");

// GET /api/translations/{id}
// → Translation detail
app.MapGet("/api/translations/{id}", async (string id, TranslationService svc) =>
{
    var t = await svc.GetTranslationAsync(id);
    return t is not null
        ? Results.Ok(ToTranslationDto(t))
        : Results.NotFound(new { error = $"Translation '{id}' not found" });
})
.WithName("GetTranslation")
.WithSummary("Get metadata for a specific translation by its ID (e.g. amhNTLB)");

// GET /api/translations/{id}/books
// → [{bookCode, bookName, testament}]
app.MapGet("/api/translations/{id}/books", async (string id, VerseService svc) =>
{
    var books = await svc.GetBooksAsync(id);
    return books.Count > 0
        ? Results.Ok(books)
        : Results.NotFound(new { error = $"No books found for translation '{id}'" });
})
.WithName("GetTranslationBooks")
.WithSummary("List all books available in a translation");

// ════════════════════════════════════════════════════════════════════════════
// VERSE ENDPOINTS  (all require: translation=<translationId>)
// ════════════════════════════════════════════════════════════════════════════

// GET /api/verse?translation=amhNTLB&book=JHN&chapter=3&verse=16
app.MapGet("/api/verse", async (
    string translation, string book, int chapter, int verse,
    VerseService svc) =>
{
    var result = await svc.GetVerseAsync(translation, book, chapter, verse);
    return result is not null
        ? Results.Ok(ToVerseDto(result))
        : Results.NotFound(new
          {
              error = $"Verse not found: {book} {chapter}:{verse} in '{translation}'"
          });
})
.WithName("GetVerse")
.WithSummary("Get a single verse — e.g. ?translation=amhNTLB&book=JHN&chapter=3&verse=16");

// GET /api/chapter?translation=amhNTLB&book=GEN&chapter=1
app.MapGet("/api/chapter", async (
    string translation, string book, int chapter,
    VerseService svc) =>
{
    var verses = await svc.GetChapterAsync(translation, book, chapter);
    if (verses.Count == 0)
        return Results.NotFound(new
        {
            error = $"Chapter not found: {book} {chapter} in '{translation}'"
        });

    return Results.Ok(new
    {
        translationId   = translation,
        translationName = verses[0].TranslationName,
        language        = verses[0].Language,
        country         = verses[0].Country,
        book            = verses[0].BookName,
        bookCode        = verses[0].BookCode,
        chapter,
        testament       = verses[0].Testament,
        verseCount      = verses.Count,
        verses          = verses.Select(ToVerseDto),
    });
})
.WithName("GetChapter")
.WithSummary("Get all verses in a chapter");

// GET /api/verse/range?translation=amhNTLB&book=JHN&chapter=3&from=16&to=21
app.MapGet("/api/verse/range", async (
    string translation, string book, int chapter, int from, int to,
    VerseService svc) =>
{
    if (from > to)
        return Results.BadRequest(new { error = "'from' must be ≤ 'to'" });

    var verses = await svc.GetVerseRangeAsync(translation, book, chapter, from, to);
    return verses.Count > 0
        ? Results.Ok(verses.Select(ToVerseDto))
        : Results.NotFound(new
          {
              error = $"No verses found: {book} {chapter}:{from}-{to} in '{translation}'"
          });
})
.WithName("GetVerseRange")
.WithSummary("Get a range of verses — e.g. John 3:16-21");

// ════════════════════════════════════════════════════════════════════════════
// SEARCH ENDPOINTS
// ════════════════════════════════════════════════════════════════════════════

// GET /api/search?translation=amhNTLB&q=ፍቅር&page=1&pageSize=20
// GET /api/search?country=Ethiopia&q=ፍቅር&page=1&pageSize=20
app.MapGet("/api/search", async (
    string q,
    VerseService svc,
    string? translation = null,
    string? country     = null,
    int     page        = 1,
    int     pageSize    = 20) =>
{
    if (string.IsNullOrWhiteSpace(q))
        return Results.BadRequest(new { error = "'q' is required" });

    if (string.IsNullOrWhiteSpace(translation) && string.IsNullOrWhiteSpace(country))
        return Results.BadRequest(new
        {
            error = "Provide 'translation' (single translation) or 'country' (search all translations in a country)"
        });

    page     = Math.Max(1, page);
    pageSize = Math.Clamp(pageSize, 1, 100);

    var (results, total) = await svc.SearchAsync(translation, country, q, page, pageSize);

    return Results.Ok(new
    {
        query        = q,
        translation,
        country,
        total,
        page,
        pageSize,
        totalPages   = (int)Math.Ceiling((double)total / pageSize),
        results      = results.Select(ToVerseDto),
    });
})
.WithName("SearchVerses")
.WithSummary("Search verses by text — scope to one translation or all translations in a country");

app.Run();
