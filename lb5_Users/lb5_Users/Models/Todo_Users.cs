using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace lb5_Users.Models
{
    public class Todo_Users
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string? Id { get; set; }

        public required string Username { get; set; }

        public required string Password { get; set; }

        public DateTime BirthDate { get; set; }

        public DateTime CreatedAt { get; set; }

        public int RegisteredObjects { get; set; } = 0;
    }
}
