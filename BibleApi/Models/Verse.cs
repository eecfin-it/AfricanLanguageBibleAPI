using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace BibleApi.Models;

public class Verse
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }

    [BsonElement("translation_id")]
    public string TranslationId { get; set; } = "";

    [BsonElement("translation_name")]
    public string TranslationName { get; set; } = "";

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

    [BsonElement("book_code")]
    public string BookCode { get; set; } = "";

    [BsonElement("book_name")]
    public string BookName { get; set; } = "";

    [BsonElement("chapter")]
    public int Chapter { get; set; }

    [BsonElement("verse")]
    public int VerseNumber { get; set; }

    [BsonElement("text")]
    public string Text { get; set; } = "";

    [BsonElement("testament")]
    public string Testament { get; set; } = "";
}
