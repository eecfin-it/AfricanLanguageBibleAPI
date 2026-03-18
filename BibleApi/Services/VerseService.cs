using BibleApi.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace BibleApi.Services;

public class VerseService(IMongoCollection<Verse> collection)
{
    public async Task<(List<BookDto> Items, long Total)> GetBooksAsync(
        string translationId, int page, int pageSize)
    {
        var pipeline = new[]
        {
            new BsonDocument("$match",
                new BsonDocument("translation_id", translationId)),
            new BsonDocument("$group", new BsonDocument
            {
                { "_id",       "$book_code" },
                { "bookName",  new BsonDocument("$first", "$book_name") },
                { "testament", new BsonDocument("$first", "$testament") },
            }),
            new BsonDocument("$sort", new BsonDocument("_id", 1)),
        };

        var cursor = await collection.AggregateAsync<BsonDocument>(pipeline);
        var all    = await cursor.ToListAsync();

        long total = all.Count;

        var items = all
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(d => new BookDto(
                BookCode:  d["_id"].AsString,
                BookName:  d["bookName"].AsString,
                Testament: d["testament"].AsString
            ))
            .ToList();

        return (items, total);
    }

    public async Task<Verse?> GetVerseAsync(
        string translationId, string book, int chapter, int verse)
    {
        var filter = BookFilter(translationId, book)
            & Builders<Verse>.Filter.Eq(v => v.Chapter, chapter)
            & Builders<Verse>.Filter.Eq(v => v.VerseNumber, verse);

        return await collection.Find(filter).FirstOrDefaultAsync();
    }

    public async Task<(List<Verse> Items, long Total)> GetChapterAsync(
        string translationId, string book, int chapter)
    {
        var filter = BookFilter(translationId, book)
            & Builders<Verse>.Filter.Eq(v => v.Chapter, chapter);

        var items = await collection.Find(filter).SortBy(v => v.VerseNumber).ToListAsync();
        return (items, items.Count);
    }

    public async Task<(List<Verse> Items, long Total)> GetVerseRangeAsync(
        string translationId, string book, int chapter, int from, int to)
    {
        var filter = BookFilter(translationId, book)
            & Builders<Verse>.Filter.Eq(v => v.Chapter, chapter)
            & Builders<Verse>.Filter.Gte(v => v.VerseNumber, from)
            & Builders<Verse>.Filter.Lte(v => v.VerseNumber, to);

        var items = await collection.Find(filter).SortBy(v => v.VerseNumber).ToListAsync();
        return (items, items.Count);
    }

    public async Task<(List<Verse> Items, long Total)> SearchAsync(
        string? translationId, string? country, string query, int page, int pageSize)
    {
        FilterDefinition<Verse> scope = translationId is not null
            ? Builders<Verse>.Filter.Eq(v => v.TranslationId, translationId)
            : Builders<Verse>.Filter.Eq(v => v.Country, country!);

        var filter = scope
            & Builders<Verse>.Filter.Regex(v => v.Text, new BsonRegularExpression(query, "i"));

        var total = await collection.CountDocumentsAsync(filter);
        var items = await collection.Find(filter)
            .Skip((page - 1) * pageSize)
            .Limit(pageSize)
            .ToListAsync();

        return (items, total);
    }

    /// <summary>
    /// Lookup verses by book/chapter/verse(s) scoped to language and/or country.
    /// Returns one BiblePassageDto per matching translation, with verses combined into a single text.
    /// </summary>
    public async Task<(List<BiblePassageDto> Items, long Total)> LookupAsync(
        string book, int chapter, int? verse, int? from, int? to,
        string? language, string? country,
        int page, int pageSize)
    {
        // Trim all inputs so stray spaces in URLs don't cause mismatches
        book     = book.Trim();
        language = language?.Trim();
        country  = country?.Trim();

        // Exact book match: anchor the regex so "John" does not match "1 John"
        var bookFilter =
            Builders<Verse>.Filter.Eq(v => v.BookCode, book.ToUpper())
            | Builders<Verse>.Filter.Regex(v => v.BookName,
                new BsonRegularExpression($"^{System.Text.RegularExpressions.Regex.Escape(book)}$", "i"));

        var filter = Builders<Verse>.Filter.Eq(v => v.Chapter, chapter) & bookFilter;

        if (!string.IsNullOrWhiteSpace(language))
            filter &= Builders<Verse>.Filter.Regex(v => v.Language, new BsonRegularExpression(language, "i"));
        if (!string.IsNullOrWhiteSpace(country))
            filter &= Builders<Verse>.Filter.Regex(v => v.Country, new BsonRegularExpression(country, "i"));

        if (verse.HasValue)
            filter &= Builders<Verse>.Filter.Eq(v => v.VerseNumber, verse.Value);
        else if (from.HasValue && to.HasValue)
            filter &= Builders<Verse>.Filter.Gte(v => v.VerseNumber, from.Value)
                    & Builders<Verse>.Filter.Lte(v => v.VerseNumber, to.Value);

        // Fetch all matching verses (no skip/limit yet — we group first)
        var rows = await collection.Find(filter)
            .SortBy(v => v.TranslationId)
            .ThenBy(v => v.VerseNumber)
            .ToListAsync();

        // Group by translation → one passage per translation
        var passages = rows
            .GroupBy(v => v.TranslationId)
            .Select(g =>
            {
                var ordered = g.OrderBy(v => v.VerseNumber).ToList();
                var first   = ordered.First();
                // Combine: "1text1 2text2 3text3…"
                var combined = string.Join(" ", ordered.Select(v => $"{v.VerseNumber}{v.Text}"));
                return new BiblePassageDto(
                    TranslationId:   first.TranslationId,
                    TranslationName: first.TranslationName,
                    Language:        first.Language,
                    LanguageNative:  first.LanguageNative,
                    Country:         first.Country,
                    CountryCode:     first.CountryCode,
                    Book:            first.BookName,
                    BookCode:        first.BookCode,
                    Chapter:         first.Chapter,
                    FromVerse:       ordered.First().VerseNumber,
                    ToVerse:         ordered.Last().VerseNumber,
                    Text:            combined,
                    Testament:       first.Testament
                );
            })
            .OrderBy(p => p.Country)
            .ThenBy(p => p.Language)
            .ThenBy(p => p.TranslationId)
            .ToList();

        long total = passages.Count;
        var items  = passages.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return (items, total);
    }

    private static FilterDefinition<Verse> BookFilter(string translationId, string book) =>
        Builders<Verse>.Filter.Eq(v => v.TranslationId, translationId)
        & (Builders<Verse>.Filter.Eq(v => v.BookCode, book.ToUpper())
            | Builders<Verse>.Filter.Regex(
                v => v.BookName, new BsonRegularExpression(book, "i")));
}
