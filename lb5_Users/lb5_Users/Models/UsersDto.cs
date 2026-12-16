namespace lb5_Users.Models
{
    public class UsersDto
    {
        public required string Username { get; set; } = string.Empty;

        public required string Password { get; set; } = string.Empty;

        public DateTime BirthDate { get; set; } = DateTime.MinValue;

        public DateTime CreatedAt { get; set; } = DateTime.MinValue;

    }
}
