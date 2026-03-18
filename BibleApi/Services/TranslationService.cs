using BibleApi.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace BibleApi.Services;

public class TranslationService(IMongoCollection<Translation> collection)
{
    /// <summary>
    /// Returns only countries that have at least one imported Bible translation,
    /// sorted alphabetically, with pagination.
    /// </summary>
    public async Task<(List<CountryDto> Items, long Total)> GetCountriesAsync(
        int page, int pageSize)
    {
        var pipeline = new[]
        {
            new BsonDocument("$group", new BsonDocument
            {
                { "_id",              "$country" },
                { "countryCode",      new BsonDocument("$first", "$country_code") },
                { "translationCount", new BsonDocument("$sum", 1) },
                { "languages",        new BsonDocument("$addToSet", "$language") },
            }),
            new BsonDocument("$sort", new BsonDocument("_id", 1)),
        };

        var cursor = await collection.AggregateAsync<BsonDocument>(pipeline);
        var all = await cursor.ToListAsync();

        long total = all.Count;

        var items = all
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(d => new CountryDto(
                Country:          d["_id"].AsString,
                CountryCode:      d["countryCode"].IsBsonNull ? "" : d["countryCode"].AsString,
                TranslationCount: d["translationCount"].AsInt32,
                Languages:        d["languages"].AsBsonArray
                                      .Select(l => l.AsString)
                                      .OrderBy(l => l)
                                      .ToList()
            ))
            .ToList();

        return (items, total);
    }

    /// <summary>
    /// Returns translations filtered by optional country / language / testament scope, with pagination.
    /// testament: "full bible" | "new testament" | "old testament"
    /// </summary>
    public async Task<(List<Translation> Items, long Total)> GetTranslationsAsync(
        string? country, string? language, string? testament, int page, int pageSize)
    {
        var filter = Builders<Translation>.Filter.Empty;

        if (!string.IsNullOrWhiteSpace(country))
            filter &= Builders<Translation>.Filter.Regex(
                t => t.Country, new BsonRegularExpression(country, "i"));

        if (!string.IsNullOrWhiteSpace(language))
            filter &= Builders<Translation>.Filter.Regex(
                t => t.Language, new BsonRegularExpression(language, "i"));

        if (!string.IsNullOrWhiteSpace(testament))
        {
            var scope = testament.Trim().ToLowerInvariant();
            filter &= scope switch
            {
                "full bible" or "full" or "both"
                    => Builders<Translation>.Filter.Eq(t => t.HasOT, true)
                     & Builders<Translation>.Filter.Eq(t => t.HasNT, true),
                "new testament" or "nt"
                    => Builders<Translation>.Filter.Eq(t => t.HasOT, false)
                     & Builders<Translation>.Filter.Eq(t => t.HasNT, true),
                "old testament" or "ot"
                    => Builders<Translation>.Filter.Eq(t => t.HasOT, true)
                     & Builders<Translation>.Filter.Eq(t => t.HasNT, false),
                _ => Builders<Translation>.Filter.Empty,
            };
        }

        var total = await collection.CountDocumentsAsync(filter);
        var items = await collection
            .Find(filter)
            .SortBy(t => t.Country)
            .ThenBy(t => t.Language)
            .Skip((page - 1) * pageSize)
            .Limit(pageSize)
            .ToListAsync();

        return (items, total);
    }

    public async Task<Translation?> GetTranslationAsync(string translationId) =>
        await collection
            .Find(t => t.TranslationId == translationId)
            .FirstOrDefaultAsync();

    /// <summary>
    /// Returns languages grouped with their translations, optionally filtered by country.
    /// </summary>
    public async Task<(List<LanguageDto> Items, long Total)> GetLanguagesAsync(
        string? country, int page, int pageSize)
    {
        var filter = Builders<Translation>.Filter.Empty;
        if (!string.IsNullOrWhiteSpace(country))
            filter &= Builders<Translation>.Filter.Regex(
                t => t.Country, new BsonRegularExpression(country, "i"));

        var translations = await collection
            .Find(filter)
            .SortBy(t => t.Country)
            .ThenBy(t => t.Language)
            .ToListAsync();

        // Group by country + language
        var grouped = translations
            .GroupBy(t => (t.Country, t.Language))
            .Select(g =>
            {
                var first = g.First();
                var scope = (first.HasOT, first.HasNT) switch
                {
                    (true,  true)  => "Full Bible",
                    (false, true)  => "New Testament Only",
                    (true,  false) => "Old Testament Only",
                    _              => "Unknown",
                };
                return new LanguageDto(
                    Language:         first.Language,
                    LanguageNative:   first.LanguageNative,
                    Country:          first.Country,
                    CountryCode:      first.CountryCode,
                    TranslationCount: g.Count(),
                    Translations:     g.Select(t => new LanguageTranslationDto(
                        TranslationId: t.TranslationId,
                        Name:          t.Name,
                        Scope: (t.HasOT, t.HasNT) switch
                        {
                            (true,  true)  => "Full Bible",
                            (false, true)  => "New Testament Only",
                            (true,  false) => "Old Testament Only",
                            _              => "Unknown",
                        }
                    )).ToList()
                );
            })
            .OrderBy(l => l.Country)
            .ThenBy(l => l.Language)
            .ToList();

        long total = grouped.Count;
        var items = grouped.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return (items, total);
    }
}
