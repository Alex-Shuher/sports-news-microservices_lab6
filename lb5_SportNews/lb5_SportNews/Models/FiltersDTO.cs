namespace lb5_SportNews.Models
{
    public class FiltersDTO
    {
        public string? SportType { get; set; }
        public string? Author { get; set; }
        public string? Source { get; set; }
        public DateTime? DateIs { get; set; }
        public DateTime? DateFrom { get; set; }
        public DateTime? DateTo { get; set; }
    }
}
