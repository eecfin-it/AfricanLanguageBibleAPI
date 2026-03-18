using BibleApi.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace BibleApi.Services;

public class TranslationService(IMongoCollection<Translation> collection)
{
    // Complete list of African countries with ISO 3166-1 alpha-2 codes.
    // Used to return ALL countries in /api/countries even before any translations
    // are imported for them (they appear with translationCount: 0).
    private static readonly (string Name, string Code)[] AfricanCountries =
    [
        ("Algeria",                           "DZ"),
        ("Angola",                            "AO"),
        ("Benin",                             "BJ"),
        ("Botswana",                          "BW"),
        ("Burkina Faso",                      "BF"),
        ("Burundi",                           "BI"),
        ("Cabo Verde",                        "CV"),
        ("Cameroon",                          "CM"),
        ("Central African Republic",          "CF"),
        ("Chad",                              "TD"),
        ("Comoros",                           "KM"),
        ("Congo",                             "CG"),
        ("Democratic Republic of the Congo",  "CD"),
        ("Côte d'Ivoire",                     "CI"),
        ("Djibouti",                          "DJ"),
        ("Egypt",                             "EG"),
        ("Equatorial Guinea",                 "GQ"),
        ("Eritrea",                           "ER"),
        ("Eswatini",                          "SZ"),
        ("Ethiopia",                          "ET"),
        ("Gabon",                             "GA"),
        ("Gambia",                            "GM"),
        ("Ghana",                             "GH"),
        ("Guinea",                            "GN"),
        ("Guinea-Bissau",                     "GW"),
        ("Kenya",                             "KE"),
        ("Lesotho",                           "LS"),
        ("Liberia",                           "LR"),
        ("Libya",                             "LY"),
        ("Madagascar",                        "MG"),
        ("Malawi",                            "MW"),
        ("Mali",                              "ML"),
        ("Mauritania",                        "MR"),
        ("Mauritius",                         "MU"),
        ("Morocco",                           "MA"),
        ("Mozambique",                        "MZ"),
        ("Namibia",                           "NA"),
        ("Niger",                             "NE"),
        ("Nigeria",                           "NG"),
        ("Rwanda",                            "RW"),
        ("São Tomé and Príncipe",             "ST"),
        ("Senegal",                           "SN"),
        ("Seychelles",                        "SC"),
        ("Sierra Leone",                      "SL"),
        ("Somalia",                           "SO"),
        ("South Africa",                      "ZA"),
        ("South Sudan",                       "SS"),
        ("Sudan",                             "SD"),
        ("Tanzania",                          "TZ"),
        ("Togo",                              "TG"),
        ("Tunisia",                           "TN"),
        ("Uganda",                            "UG"),
        ("Zambia",                            "ZM"),
        ("Zimbabwe",                          "ZW"),
    ];

    /// <summary>
    /// Returns all 54 African countries. Countries with imported translations
    /// show their translationCount and language list; others show count = 0.
    /// </summary>
    public async Task<List<object>> GetCountriesAsync()
    {
        // Aggregate imported translations by country
        var pipeline = new[]
        {
            new BsonDocument("$group", new BsonDocument
            {
                { "_id",              "$country" },
                { "translationCount", new BsonDocument("$sum", 1) },
                { "languages",        new BsonDocument("$addToSet", "$language") },
            }),
        };

        var cursor = await collection.AggregateAsync<BsonDocument>(pipeline);
        var imported = await cursor.ToListAsync();

        // Build lookup: country name → { count, languages }
        var lookup = imported.ToDictionary(
            d => d["_id"].AsString,
            d => (
                Count: d["translationCount"].AsInt32,
                Languages: d["languages"].AsBsonArray
                    .Select(l => l.AsString)
                    .OrderBy(l => l)
                    .ToList()
            )
        );

        // Merge static list with imported data
        return AfricanCountries
            .Select(c =>
            {
                lookup.TryGetValue(c.Name, out var data);
                return (object)new
                {
                    country          = c.Name,
                    countryCode      = c.Code,
                    translationCount = data.Count,
                    languages        = data.Languages ?? [],
                    hasData          = data.Count > 0,
                };
            })
            .ToList<object>();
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
