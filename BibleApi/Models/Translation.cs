using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace BibleApi.Models;

public class Translation
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }

    [BsonElement("translation_id")]
    public string TranslationId { get; set; } = "";

    [BsonElement("name")]
    public string Name { get; set; } = "";

    [BsonElement("language")]
    public string Language { get; set; } = "";

    [BsonElement("language_native")]
    public string LanguageNative { get; set; } = "";

    [BsonElement("country")]
    public string Country { get; set; } = "";

    [BsonElement("country_code")]
    public string CountryCode { get; set; } = "";

    [BsonElement("continent")]
    public string Continent { get; set; } = "";

    [BsonElement("total_verses")]
    public int TotalVerses { get; set; }

    [BsonElement("books")]
    public List<string> Books { get; set; } = [];

    [BsonElement("has_ot")]
    public bool HasOT { get; set; }

    [BsonElement("has_nt")]
    public bool HasNT { get; set; }

    [BsonElement("is_free")]
    public bool IsFree { get; set; }

    [BsonElement("imported_at")]
    public string ImportedAt { get; set; } = "";
}
