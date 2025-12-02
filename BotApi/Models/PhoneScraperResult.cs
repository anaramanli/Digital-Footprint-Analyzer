namespace BotApi.Models
{
    public class PhoneScraperResult
    {
        public string PhoneNumber { get; set; }
        public string CountryCode { get; set; }
        public int TotalFound { get; set; }
        public List<PhoneFoundResult> Results { get; set; } = new();
        public string Timestamp { get; set; }
    }
}
