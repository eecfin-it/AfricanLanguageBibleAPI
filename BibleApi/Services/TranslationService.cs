using BibleApi.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace BibleApi.Services;

public class TranslationService(IMongoCollection<Translation> collection)
{
    public async Task<List<object>> GetCountriesAsync()
    {
        var pipeline = new[]
        {
            new BsonDocument("$group", new BsonDocument
            {
                { "_id", "$country" },
                { "countryCode",       new BsonDocument("$first", "$country_code") },
                { "translationCount",  new BsonDocument("$sum", 1) },
                { "languages", new BsonDocument("$addToSet", "$language") },
            }),
            new BsonDocument("$sort", new BsonDocument("_id", 1)),
        };

        var cursor = await collection.AggregateAsync<BsonDocument>(pipeline);
        var docs = await cursor.ToListAsync();

        return docs.Select(d => (object)new
        {
            country = d["_id"].AsString,
            countryCode = d["countryCode"].IsBsonNull ? "" : d["countryCode"].AsString,
            translationCount = d["translationCount"].AsInt32,
            languages = d["languages"].AsBsonArray
                .Select(l => l.AsString)
                .OrderBy(l => l)
                .ToList(),
        }).ToList();
    }

    public async Task<List<Translation>> GetTranslationsAsync(
        string? country, string? language)
    {
        var filter = Builders<Translation>.Filter.Empty;

        if (!string.IsNullOrWhiteSpace(country))
            filter &= Builders<Translation>.Filter.Regex(
                t => t.Country, new BsonRegularExpression(country, "i"));

        if (!string.IsNullOrWhiteSpace(language))
            filter &= Builders<Translation>.Filter.Regex(
                t => t.Language, new BsonRegularExpression(language, "i"));

        return await collection
            .Find(filter)
            .SortBy(t => t.Country)
            .ThenBy(t => t.Language)
            .ToListAsync();
    }

    public async Task<Translation?> GetTranslationAsync(string translationId) =>
        await collection
            .Find(t => t.TranslationId == translationId)
            .FirstOrDefaultAsync();
}
