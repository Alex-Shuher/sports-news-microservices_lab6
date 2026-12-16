namespace lb5_SportNews.Models
{
    public class SportNewsDto
    {
        public string Title { get; set; } = string.Empty;

        public string Discription { get; set; } = string.Empty;

        public string SportType { get; set; } = string.Empty;

        public DateTime Date { get; set; } = DateTime.MinValue;

        public string Author { get; set; } = string.Empty;

        public string Source { get; set; } = string.Empty;
    }
}
