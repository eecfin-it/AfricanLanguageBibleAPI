using BibleApi.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace BibleApi.Services;

public class VerseService(IMongoCollection<Verse> collection)
{
    public async Task<List<object>> GetBooksAsync(string translationId)
    {
        var pipeline = new[]
        {
            new BsonDocument("$match",
                new BsonDocument("translation_id", translationId)),
            new BsonDocument("$group", new BsonDocument
            {
                { "_id", "$book_code" },
                { "bookName",  new BsonDocument("$first", "$book_name") },
                { "testament", new BsonDocument("$first", "$testament") },
            }),
            new BsonDocument("$sort", new BsonDocument("_id", 1)),
        };

        var cursor = await collection.AggregateAsync<BsonDocument>(pipeline);
        var docs = await cursor.ToListAsync();

        return docs.Select(d => (object)new
        {
            bookCode = d["_id"].AsString,
            bookName = d["bookName"].AsString,
            testament = d["testament"].AsString,
        }).ToList();
    }

    public async Task<Verse?> GetVerseAsync(
        string translationId, string book, int chapter, int verse)
    {
        var filter = BookFilter(translationId, book)
            & Builders<Verse>.Filter.Eq(v => v.Chapter, chapter)
            & Builders<Verse>.Filter.Eq(v => v.VerseNumber, verse);

        return await collection.Find(filter).FirstOrDefaultAsync();
    }

    public async Task<List<Verse>> GetChapterAsync(
        string translationId, string book, int chapter)
    {
        var filter = BookFilter(translationId, book)
            & Builders<Verse>.Filter.Eq(v => v.Chapter, chapter);

        return await collection.Find(filter).SortBy(v => v.VerseNumber).ToListAsync();
    }

    public async Task<List<Verse>> GetVerseRangeAsync(
        string translationId, string book, int chapter, int from, int to)
    {
        var filter = BookFilter(translationId, book)
            & Builders<Verse>.Filter.Eq(v => v.Chapter, chapter)
            & Builders<Verse>.Filter.Gte(v => v.VerseNumber, from)
            & Builders<Verse>.Filter.Lte(v => v.VerseNumber, to);

        return await collection.Find(filter).SortBy(v => v.VerseNumber).ToListAsync();
    }

    /// <summary>
    /// Search within a specific translation, or across all translations in a country.
    /// Exactly one of <paramref name="translationId"/> or <paramref name="country"/> must be provided.
    /// </summary>
    public async Task<(List<Verse> Results, long Total)> SearchAsync(
        string? translationId, string? country, string query, int page, int pageSize)
    {
        FilterDefinition<Verse> scope = translationId is not null
            ? Builders<Verse>.Filter.Eq(v => v.TranslationId, translationId)
            : Builders<Verse>.Filter.Eq(v => v.Country, country!);

        var filter = scope
            & Builders<Verse>.Filter.Regex(v => v.Text, new BsonRegularExpression(query, "i"));

        var total = await collection.CountDocumentsAsync(filter);
        var results = await collection.Find(filter)
            .Skip((page - 1) * pageSize)
            .Limit(pageSize)
            .ToListAsync();

        return (results, total);
    }

    private static FilterDefinition<Verse> BookFilter(string translationId, string book) =>
        Builders<Verse>.Filter.Eq(v => v.TranslationId, translationId)
        & (Builders<Verse>.Filter.Eq(v => v.BookCode, book.ToUpper())
            | Builders<Verse>.Filter.Regex(
                v => v.BookName, new BsonRegularExpression(book, "i")));
}
