using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using System.Text.Json.Serialization;

namespace lb5_SportNews.Models
{
    public class Todo_SportNews
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string? Id { get; set; }

        public required string Title { get; set; }

        public required string Discription { get; set; }

        public required string SportType { get; set; }

        public DateTime Date { get; set; }

        public required string Author { get; set; }

        public required string Source { get; set; }

        public int IsActivated { get; set; } = 0;

        public DateTime? ActivatedAt { get; set; } = null;
    }
}
