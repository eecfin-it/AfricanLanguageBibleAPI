using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace BibleApi.Models;

public class Verse
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }

    [BsonElement("language")]
    public string Language { get; set; } = "";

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
