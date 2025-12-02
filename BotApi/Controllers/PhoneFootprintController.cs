using Microsoft.AspNetCore.Mvc;
using System.Text.RegularExpressions;

namespace BotApi.Controllers
{
    [ApiController]
    [Route("api/phone-footprint")]
    public class PhoneFootprintController : ControllerBase
    {
        private readonly HttpClient _httpClient;

        public PhoneFootprintController(IHttpClientFactory httpClientFactory)
        {
            _httpClient = httpClientFactory.CreateClient();
            _httpClient.DefaultRequestHeaders.Add("User-Agent",
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");
            _httpClient.Timeout = TimeSpan.FromSeconds(15);
        }

        /// <summary>
        /// Find Phone Number Footprints on Web (Google + Platform Search)
        /// </summary>
        [HttpGet("search/{phoneNumber}")]
        public async Task<IActionResult> SearchPhoneFootprint(string phoneNumber)
        {
            if (string.IsNullOrWhiteSpace(phoneNumber))
                return BadRequest(new { error = "Phone number cannot be empty." });

            try
            {
                var cleanedPhone = NormalizePhoneNumber(phoneNumber);
                var allResults = new List<PhoneFootprint>();

                // 1. Search on specific platforms
                var instagramResults = await SearchInstagram(cleanedPhone);
                allResults.AddRange(instagramResults);

                var linkedinResults = await SearchLinkedIn(cleanedPhone);
                allResults.AddRange(linkedinResults);

                var telegramResults = await SearchTelegram(cleanedPhone);
                allResults.AddRange(telegramResults);

                var whatsappResults = await SearchWhatsApp(cleanedPhone);
                allResults.AddRange(whatsappResults);

                var twitterResults = await SearchTwitter(cleanedPhone);
                allResults.AddRange(twitterResults);

                var googleResults = await SearchGoogle(cleanedPhone);
                allResults.AddRange(googleResults);


                return Ok(new
                {
                    search_query = phoneNumber,
                    search_timestamp = DateTime.UtcNow,
                    phone_number = cleanedPhone,
                    results_count = allResults.Count,
                    footprints = allResults.OrderByDescending(r => r.Confidence),
                    summary = new
                    {
                        total_found = allResults.Count,
                        by_platform = allResults.GroupBy(r => r.Platform)
                            .Select(g => new { platform = g.Key, count = g.Count() })
                    }
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = $"Phone footprint search failed: {ex.Message}" });
            }
        }

        // --- SEARCH METHODS ---

        private async Task<List<PhoneFootprint>> SearchInstagram(string phoneNumber)
        {
            var results = new List<PhoneFootprint>();
            try
            {
                // Search Instagram for phone in bios
                var searchUrl = $"https://www.instagram.com/explore/search/string/?q={Uri.EscapeDataString(phoneNumber)}";
                var response = await _httpClient.GetAsync(searchUrl);

                if (response.IsSuccessStatusCode)
                {
                    var content = await response.Content.ReadAsStringAsync();

                    // Extract usernames from HTML
                    var userPattern = @"(?:href=[""'])?(?:https?://)?(?:www\.)?instagram\.com/([a-zA-Z0-9_.]+)";
                    var matches = Regex.Matches(content, userPattern);

                    foreach (Match match in matches)
                    {
                        if (match.Groups.Count > 1)
                        {
                            var username = match.Groups[1].Value;
                            if (!string.IsNullOrEmpty(username) && username.Length > 2)
                            {
                                results.Add(new PhoneFootprint
                                {
                                    Platform = "Instagram",
                                    Username = username,
                                    ProfileUrl = $"https://www.instagram.com/{username}",
                                    PhoneFound = true,
                                    Confidence = 75
                                });
                            }
                        }
                    }
                }
            }
            catch { }

            return results;
        }

        private async Task<List<PhoneFootprint>> SearchLinkedIn(string phoneNumber)
        {
            var results = new List<PhoneFootprint>();
            try
            {
                var searchUrl = $"https://www.linkedin.com/search/results/people/?keywords={Uri.EscapeDataString(phoneNumber)}";
                var response = await _httpClient.GetAsync(searchUrl);

                if (response.IsSuccessStatusCode)
                {
                    var content = await response.Content.ReadAsStringAsync();

                    // Extract profile names
                    var namePattern = @"<span[^>]*class=""[^""]*actor-name[^""]*""[^>]*>([^<]+)</span>";
                    var matches = Regex.Matches(content, namePattern);

                    foreach (Match match in matches.Take(5)) // Limit to 5 results
                    {
                        if (match.Groups.Count > 1)
                        {
                            var name = match.Groups[1].Value.Trim();
                            if (!string.IsNullOrEmpty(name) && name.Length > 2)
                            {
                                results.Add(new PhoneFootprint
                                {
                                    Platform = "LinkedIn",
                                    Name = name,
                                    ProfileUrl = $"https://www.linkedin.com/search/results/people/?keywords={Uri.EscapeDataString(phoneNumber)}",
                                    PhoneFound = true,
                                    Confidence = 60
                                });
                            }
                        }
                    }
                }
            }
            catch { }

            return results;
        }

        private async Task<List<PhoneFootprint>> SearchTelegram(string phoneNumber)
        {
            var results = new List<PhoneFootprint>();
            try
            {
                // Telegram doesn't allow direct searches, but we can check if it's a valid Telegram format
                if (Regex.IsMatch(phoneNumber, @"^\+\d{1,3}\d{6,14}$"))
                {
                    results.Add(new PhoneFootprint
                    {
                        Platform = "Telegram",
                        PhoneNumber = phoneNumber,
                        ProfileUrl = $"https://t.me/+{phoneNumber.TrimStart('+')}",
                        PhoneFound = true,
                        Confidence = 50,
                        Note = "Potential Telegram contact link"
                    });
                }
            }
            catch { }

            return results;
        }

        private async Task<List<PhoneFootprint>> SearchWhatsApp(string phoneNumber)
        {
            var results = new List<PhoneFootprint>();
            try
            {
                if (Regex.IsMatch(phoneNumber, @"^\+\d{1,3}\d{6,14}$"))
                {
                    results.Add(new PhoneFootprint
                    {
                        Platform = "WhatsApp",
                        PhoneNumber = phoneNumber,
                        ProfileUrl = $"https://wa.me/{phoneNumber.TrimStart('+')}",
                        PhoneFound = true,
                        Confidence = 55,
                        Note = "WhatsApp contact link"
                    });
                }
            }
            catch { }

            return results;
        }

        private async Task<List<PhoneFootprint>> SearchTwitter(string phoneNumber)
        {
            var results = new List<PhoneFootprint>();
            try
            {
                var searchUrl = $"https://twitter.com/search?q={Uri.EscapeDataString(phoneNumber)}";
                var response = await _httpClient.GetAsync(searchUrl);

                if (response.IsSuccessStatusCode)
                {
                    var content = await response.Content.ReadAsStringAsync();

                    // Extract Twitter handles
                    var handlePattern = @"@([a-zA-Z0-9_]{1,15})";
                    var matches = Regex.Matches(content, handlePattern);

                    foreach (Match match in matches.Take(5))
                    {
                        if (match.Groups.Count > 1)
                        {
                            var handle = match.Groups[1].Value;
                            results.Add(new PhoneFootprint
                            {
                                Platform = "Twitter",
                                Username = handle,
                                ProfileUrl = $"https://twitter.com/{handle}",
                                PhoneFound = true,
                                Confidence = 65
                            });
                        }
                    }
                }
            }
            catch { }

            return results;
        }

        private async Task<List<PhoneFootprint>> SearchGoogle(string phoneNumber)
        {
            var results = new List<PhoneFootprint>();
            try
            {
                var searchUrl = $"https://www.google.com/search?q={Uri.EscapeDataString(phoneNumber)}";
                var response = await _httpClient.GetAsync(searchUrl);

                if (response.IsSuccessStatusCode)
                {
                    var content = await response.Content.ReadAsStringAsync();

                    // Extract URLs containing phone number
                    var urlPattern = @"https?://[^\s<>""{}|\\^`\[\]]*";
                    var matches = Regex.Matches(content, urlPattern);

                    var platformUrls = new[] { "instagram.com", "linkedin.com", "facebook.com", "twitter.com",
                                              "telegram", "whatsapp", "youtube.com", "tiktok.com", "reddit.com" };

                    foreach (Match match in matches.Take(20))
                    {
                        var url = match.Value;
                        var platform = platformUrls.FirstOrDefault(p => url.Contains(p, StringComparison.OrdinalIgnoreCase));

                        if (!string.IsNullOrEmpty(platform))
                        {
                            results.Add(new PhoneFootprint
                            {
                                Platform = $"Google Search - {platform}",
                                ProfileUrl = url,
                                PhoneFound = true,
                                Confidence = 40,
                                Note = "Found in Google search results"
                            });
                        }
                    }
                }
            }
            catch { }

            return results;
        }

        // --- HELPER METHODS ---

        private string NormalizePhoneNumber(string phoneNumber)
        {
            var cleaned = Regex.Replace(phoneNumber, @"[\s\-\(\)]", "");

            if (!cleaned.StartsWith("+"))
            {
                if (cleaned.StartsWith("00"))
                {
                    cleaned = "+" + cleaned.Substring(2);
                }
                else if (cleaned.StartsWith("0") && cleaned.Length > 10)
                {
                    cleaned = "+994" + cleaned.Substring(1);
                }
                else if (!cleaned.StartsWith("+"))
                {
                    cleaned = "+" + cleaned;
                }
            }

            return cleaned;
        }

    }

    // --- MODELS ---

    public class PhoneFootprint
    {
        public string Platform { get; set; }
        public string Username { get; set; }
        public string Name { get; set; }
        public string PhoneNumber { get; set; }
        public string ProfileUrl { get; set; }
        public bool PhoneFound { get; set; }
        public int Confidence { get; set; } // 0-100
        public string Note { get; set; }
    }

}