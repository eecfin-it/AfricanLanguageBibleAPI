using BibleApi.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace BibleApi.Services;

public class VerseService(IMongoCollection<Verse> collection)
{
    public async Task<List<string>> GetLanguagesAsync()
    {
        var langs = await collection
            .Distinct<string>("language", Builders<Verse>.Filter.Empty)
            .ToListAsync();
        return [.. langs.Order()];
    }

    public async Task<List<object>> GetBooksAsync(string lang)
    {
        var filter = Builders<Verse>.Filter.Eq(v => v.Language, lang.ToLower());

        var pipeline = new[]
        {
            new BsonDocument("$match", new BsonDocument("language", lang.ToLower())),
            new BsonDocument("$group", new BsonDocument
            {
                { "_id", "$book_code" },
                { "book_name", new BsonDocument("$first", "$book_name") },
                { "testament", new BsonDocument("$first", "$testament") },
            }),
            new BsonDocument("$sort", new BsonDocument("_id", 1)),
        };

        var results = await collection.AggregateAsync<BsonDocument>(pipeline);
        var books = await results.ToListAsync();

        return books.Select(b => (object)new
        {
            bookCode = b["_id"].AsString,
            bookName = b["book_name"].AsString,
            testament = b["testament"].AsString,
        }).ToList();
    }

    public async Task<Verse?> GetVerseAsync(string lang, string book, int chapter, int verse)
    {
        var filter = BuildBookFilter(lang, book)
            & Builders<Verse>.Filter.Eq(v => v.Chapter, chapter)
            & Builders<Verse>.Filter.Eq(v => v.VerseNumber, verse);

        return await collection.Find(filter).FirstOrDefaultAsync();
    }

    public async Task<List<Verse>> GetChapterAsync(string lang, string book, int chapter)
    {
        var filter = BuildBookFilter(lang, book)
            & Builders<Verse>.Filter.Eq(v => v.Chapter, chapter);

        return await collection.Find(filter).SortBy(v => v.VerseNumber).ToListAsync();
    }

    public async Task<List<Verse>> GetVerseRangeAsync(
        string lang, string book, int chapter, int from, int to)
    {
        var filter = BuildBookFilter(lang, book)
            & Builders<Verse>.Filter.Eq(v => v.Chapter, chapter)
            & Builders<Verse>.Filter.Gte(v => v.VerseNumber, from)
            & Builders<Verse>.Filter.Lte(v => v.VerseNumber, to);

        return await collection.Find(filter).SortBy(v => v.VerseNumber).ToListAsync();
    }

    public async Task<(List<Verse> Results, long Total)> SearchAsync(
        string lang, string query, int page, int pageSize)
    {
        var filter = Builders<Verse>.Filter.Eq(v => v.Language, lang.ToLower())
            & Builders<Verse>.Filter.Regex(v => v.Text, new BsonRegularExpression(query, "i"));

        var total = await collection.CountDocumentsAsync(filter);
        var results = await collection.Find(filter)
            .Skip((page - 1) * pageSize)
            .Limit(pageSize)
            .ToListAsync();

        return (results, total);
    }

    private FilterDefinition<Verse> BuildBookFilter(string lang, string book)
    {
        return Builders<Verse>.Filter.Eq(v => v.Language, lang.ToLower())
            & (Builders<Verse>.Filter.Eq(v => v.BookCode, book.ToUpper())
                | Builders<Verse>.Filter.Regex(v => v.BookName, new BsonRegularExpression(book, "i")));
    }
}
