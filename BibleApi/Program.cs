using BibleApi.Models;
using BibleApi.Services;
using MongoDB.Driver;

var builder = WebApplication.CreateBuilder(args);

// ── MongoDB ────────────────────────────────────────────────────────────────────
var mongoUri = builder.Configuration["MongoDB:ConnectionString"] ?? "mongodb://localhost:27017";
var dbName = builder.Configuration["MongoDB:DatabaseName"] ?? "bible_db";

var mongoClient = new MongoClient(mongoUri);
var db = mongoClient.GetDatabase(dbName);
var versesCollection = db.GetCollection<Verse>("verses");

builder.Services.AddSingleton(versesCollection);
builder.Services.AddSingleton<VerseService>();

// ── OpenAPI / Swagger ──────────────────────────────────────────────────────────
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new() { Title = "Ethiopian Bible API", Version = "v1" });
});

// ── CORS ───────────────────────────────────────────────────────────────────────
builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy =>
        policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader()));

var app = builder.Build();

app.UseCors();
app.UseSwagger();
app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "Ethiopian Bible API v1"));

// ── Response types ─────────────────────────────────────────────────────────────
static object ToVerseDto(Verse v) => new
{
    book = v.BookName,
    bookCode = v.BookCode,
    chapter = v.Chapter,
    verse = v.VerseNumber,
    text = v.Text,
    language = v.Language,
    testament = v.Testament,
};

// ── GET /api/languages ─────────────────────────────────────────────────────────
app.MapGet("/api/languages", async (VerseService svc) =>
    Results.Ok(await svc.GetLanguagesAsync()))
    .WithName("GetLanguages")
    .WithSummary("List all available Bible languages")
    .Produces<List<string>>();

// ── GET /api/books?lang=oromo ──────────────────────────────────────────────────
app.MapGet("/api/books", async (string lang, VerseService svc) =>
{
    if (string.IsNullOrWhiteSpace(lang))
        return Results.BadRequest(new { error = "lang is required" });

    var books = await svc.GetBooksAsync(lang);
    return books.Count > 0
        ? Results.Ok(books)
        : Results.NotFound(new { error = $"No books found for language '{lang}'" });
})
.WithName("GetBooks")
.WithSummary("List all books for a given language");

// ── GET /api/verse?lang=oromo&book=JHN&chapter=3&verse=16 ─────────────────────
app.MapGet("/api/verse", async (string lang, string book, int chapter, int verse,
    VerseService svc) =>
{
    var result = await svc.GetVerseAsync(lang, book, chapter, verse);
    return result is not null
        ? Results.Ok(ToVerseDto(result))
        : Results.NotFound(new { error = $"Verse not found: {book} {chapter}:{verse} ({lang})" });
})
.WithName("GetVerse")
.WithSummary("Get a single verse by book, chapter, and verse number");

// ── GET /api/chapter?lang=amharic&book=GEN&chapter=1 ─────────────────────────
app.MapGet("/api/chapter", async (string lang, string book, int chapter,
    VerseService svc) =>
{
    var verses = await svc.GetChapterAsync(lang, book, chapter);
    if (verses.Count == 0)
        return Results.NotFound(new { error = $"Chapter not found: {book} {chapter} ({lang})" });

    return Results.Ok(new
    {
        book = verses[0].BookName,
        bookCode = verses[0].BookCode,
        chapter,
        language = lang.ToLower(),
        testament = verses[0].Testament,
        verseCount = verses.Count,
        verses = verses.Select(ToVerseDto),
    });
})
.WithName("GetChapter")
.WithSummary("Get all verses in a chapter");

// ── GET /api/verse/range?lang=oromo&book=JHN&chapter=3&from=16&to=21 ──────────
app.MapGet("/api/verse/range", async (string lang, string book, int chapter,
    int from, int to, VerseService svc) =>
{
    if (from > to)
        return Results.BadRequest(new { error = "'from' must be less than or equal to 'to'" });

    var verses = await svc.GetVerseRangeAsync(lang, book, chapter, from, to);
    return verses.Count > 0
        ? Results.Ok(verses.Select(ToVerseDto))
        : Results.NotFound(new { error = $"No verses found for {book} {chapter}:{from}-{to} ({lang})" });
})
.WithName("GetVerseRange")
.WithSummary("Get a range of verses e.g. John 3:16-21");

// ── GET /api/search?lang=tigrinya&q=ፍቅር&page=1&pageSize=20 ───────────────────
app.MapGet("/api/search", async (string lang, string q, VerseService svc,
    int page = 1, int pageSize = 20) =>
{
    if (string.IsNullOrWhiteSpace(q))
        return Results.BadRequest(new { error = "'q' query parameter is required" });

    page = Math.Max(1, page);
    pageSize = Math.Clamp(pageSize, 1, 100);

    var (results, total) = await svc.SearchAsync(lang, q, page, pageSize);

    return Results.Ok(new
    {
        query = q,
        language = lang.ToLower(),
        total,
        page,
        pageSize,
        totalPages = (int)Math.Ceiling((double)total / pageSize),
        results = results.Select(ToVerseDto),
    });
})
.WithName("SearchVerses")
.WithSummary("Search verses by text (case-insensitive, supports Unicode/Ethiopic)");

app.Run();
