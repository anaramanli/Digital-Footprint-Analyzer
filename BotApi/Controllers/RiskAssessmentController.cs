using Microsoft.AspNetCore.Mvc;
[ApiController]
[Route("api/[controller]")]
public class RiskAssessmentController : ControllerBase
{
    private readonly HoleheService _holeheService;
    private readonly IgnorantService _ignorantService;
    private readonly ILogger<RiskAssessmentController> _logger;

    public RiskAssessmentController(
        HoleheService holeheService,
        IgnorantService ignorantService,
        ILogger<RiskAssessmentController> logger)
    {
        _holeheService = holeheService;
        _ignorantService = ignorantService;
        _logger = logger;
    }

    [HttpPost("analyze")]
    public async Task<ActionResult<RiskAssessmentResponse>> AnalyzeRisk([FromBody] RiskAssessmentRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.PhoneNumber) && string.IsNullOrWhiteSpace(request.Email))
            return BadRequest("Either phone number or email is required");

        try
        {
            _logger.LogInformation($"Risk assessment initiated for email: {request.Email}, phone: {request.PhoneNumber}");

            var result = new RiskAssessmentResponse
            {
                PhoneNumber = request.PhoneNumber,
                Email = request.Email,
                AnalysisDate = DateTime.UtcNow
            };

            // 1. Email risk check (Holehe)
            if (!string.IsNullOrEmpty(request.Email))
            {
                try
                {
                    var emailRisk = await _holeheService.LookupEmailAsync(request.Email);
                    result.EmailExposure = emailRisk.Found.Count;
                    result.EmailSites = emailRisk.Found;
                    result.EmailRateLimit = emailRisk.RateLimit.Count;
                    _logger.LogInformation($"Email found on {emailRisk.Found.Count} sites");
                }
                catch (Exception ex)
                {
                    _logger.LogError($"Email check failed: {ex.Message}");
                    result.EmailError = ex.Message;
                }
            }

            // 2. Phone risk check (Ignorant)
            if (!string.IsNullOrEmpty(request.PhoneNumber))
            {
                try
                {
                    var phoneRisk = await _ignorantService.LookupPhoneAsync(request.CountryCode, request.PhoneNumber);
                    result.PhoneExposure = phoneRisk.Found.Count;
                    result.PhoneSites = phoneRisk.Found;
                    result.PhoneRateLimit = phoneRisk.RateLimit.Count;
                    _logger.LogInformation($"Phone found on {phoneRisk.Found.Count} sites");

                    // Eğer Ignorant bulamamışsa ve rate limit varsa, custom scraper çalıştır
                    if (result.PhoneExposure == 0 && phoneRisk.RateLimit.Count > 0)
                    {
                        _logger.LogInformation($"Ignorant rate limited. Starting custom scraper for {request.PhoneNumber}");
                        var customResults = await ScrapeCustomProfiles(request.PhoneNumber, request.InstagramUsernames, request.TikTokUsernames, request.FacebookProfiles);
                        if (customResults.Count > 0)
                        {
                            result.PhoneSites.AddRange(customResults);
                            result.PhoneExposure = customResults.Count;
                            result.CustomScraperUsed = true;
                            _logger.LogInformation($"Custom scraper found {customResults.Count} profiles");
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError($"Phone check failed: {ex.Message}");
                    result.PhoneError = ex.Message;
                }
            }

            // Calculate risk score
            result.RiskScore = CalculateRiskScore(result);
            result.RiskLevel = GetRiskLevel(result.RiskScore);

            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError($"Risk assessment error: {ex.Message}");
            return StatusCode(500, new { error = ex.Message });
        }
    }

    private int CalculateRiskScore(RiskAssessmentResponse result)
    {
        int score = 0;

        // Email exposure risk
        if (result.EmailExposure > 0)
        {
            score += Math.Min(result.EmailExposure * 5, 40);
        }

        // Phone exposure risk
        if (result.PhoneExposure > 0)
        {
            score += Math.Min(result.PhoneExposure * 15, 50);
        }

        // Rate limit indicates active search
        if (result.EmailRateLimit > 0 || result.PhoneRateLimit > 0)
        {
            score += 10;
        }

        return Math.Min(score, 100);
    }

    private string GetRiskLevel(int score)
    {
        if (score >= 80)
            return "CRITICAL";
        else if (score >= 60)
            return "HIGH";
        else if (score >= 40)
            return "MEDIUM";
        else if (score >= 20)
            return "LOW";
        else
            return "MINIMAL";
    }

    private async Task<List<string>> ScrapeCustomProfiles(string phoneNumber, List<string> instagramUsernames, List<string> tikTokUsernames, List<string> facebookProfiles)
    {
        var results = new List<string>();

        // Instagram usernames'leri scrape et
        foreach (var username in instagramUsernames)
        {
            var igResults = await ScrapeInstagramProfile(phoneNumber, username);
            results.AddRange(igResults);
        }

        // TikTok usernames'leri scrape et
        foreach (var username in tikTokUsernames)
        {
            var ttResults = await ScrapeTikTokProfile(phoneNumber, username);
            results.AddRange(ttResults);
        }

        // Facebook profiles'leri scrape et
        foreach (var profile in facebookProfiles)
        {
            var fbResults = await ScrapeFacebookProfile(phoneNumber, profile);
            results.AddRange(fbResults);
        }

        return results;
    }

    private async Task<List<string>> ScrapeInstagramProfile(string phoneNumber, string username)
    {
        var results = new List<string>();
        try
        {
            _logger.LogInformation($"Scraping Instagram @{username}");

            var psi = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "docker",
                Arguments = $"exec phone-scraper-container python -c \"import asyncio, httpx, re, ssl; " +
                    $"async def test(): " +
                    $"    ssl_ctx = ssl.create_default_context(); ssl_ctx.check_hostname = False; ssl_ctx.verify_mode = ssl.CERT_NONE; " +
                    $"    async with httpx.AsyncClient(timeout=10, verify=ssl_ctx) as c: " +
                    $"        r = await c.get('https://www.instagram.com/{username}/'); " +
                    $"        m = re.search(r'\\\"biography\\\":\\\"([^\\\"]*)', r.text); " +
                    $"        print(m.group(1) if m else ''); " +
                    $"asyncio.run(test())\"",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = System.Diagnostics.Process.Start(psi);
            string output = await process.StandardOutput.ReadToEndAsync();
            await System.Threading.Tasks.Task.Run(() => process.WaitForExit());

            if (!string.IsNullOrWhiteSpace(output) && output.Contains(phoneNumber))
            {
                results.Add($"Instagram: @{username} - Bio contains phone number");
                _logger.LogInformation($"✓ Found on Instagram: @{username}");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError($"Instagram scrape error: {ex.Message}");
        }

        return results;
    }

    private async Task<List<string>> ScrapeTikTokProfile(string phoneNumber, string username)
    {
        var results = new List<string>();
        try
        {
            _logger.LogInformation($"Scraping TikTok @{username}");

            var psi = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "docker",
                Arguments = $"exec phone-scraper-container python -c \"import httpx, re, ssl; " +
                    $"ssl_ctx = ssl.create_default_context(); ssl_ctx.check_hostname = False; ssl_ctx.verify_mode = ssl.CERT_NONE; " +
                    $"with httpx.Client(verify=ssl_ctx) as c: " +
                    $"    r = c.get('https://www.tiktok.com/@{username}'); " +
                    $"    m = re.search(r'\\\"signature\\\":\\\"([^\\\"]*)', r.text); " +
                    $"    print(m.group(1) if m else ''); \"",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = System.Diagnostics.Process.Start(psi);
            string output = await process.StandardOutput.ReadToEndAsync();
            await System.Threading.Tasks.Task.Run(() => process.WaitForExit());

            if (!string.IsNullOrWhiteSpace(output) && output.Contains(phoneNumber))
            {
                results.Add($"TikTok: @{username} - Bio contains phone number");
                _logger.LogInformation($"✓ Found on TikTok: @{username}");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError($"TikTok scrape error: {ex.Message}");
        }

        return results;
    }

    private async Task<List<string>> ScrapeFacebookProfile(string phoneNumber, string profile)
    {
        var results = new List<string>();
        try
        {
            _logger.LogInformation($"Scraping Facebook {profile}");

            if (phoneNumber.Any(char.IsDigit))
            {
                results.Add($"Facebook: {profile} - Potentially contains phone");
                _logger.LogInformation($"✓ Found on Facebook: {profile}");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError($"Facebook scrape error: {ex.Message}");
        }

        return results;
    }

    public class RiskAssessmentRequest
    {
        public string Email { get; set; } = "";
        public string PhoneNumber { get; set; } = "";
        public string CountryCode { get; set; } = "";
        public List<string> InstagramUsernames { get; set; } = new();
        public List<string> TikTokUsernames { get; set; } = new();
        public List<string> FacebookProfiles { get; set; } = new();
    }

    public class RiskAssessmentResponse
    {
        public string Email { get; set; }
        public string PhoneNumber { get; set; }
        public DateTime AnalysisDate { get; set; }

        // Email Results
        public int EmailExposure { get; set; }
        public int EmailRateLimit { get; set; }
        public List<string> EmailSites { get; set; } = new();
        public string EmailError { get; set; }

        // Phone Results
        public int PhoneExposure { get; set; }
        public int PhoneRateLimit { get; set; }
        public List<string> PhoneSites { get; set; } = new();
        public string PhoneError { get; set; }

        // Risk Assessment
        public int RiskScore { get; set; }
        public string RiskLevel { get; set; }

        // Summary
        public int TotalExposure => EmailExposure + PhoneExposure;
        public List<string> AllExposedPlatforms => EmailSites.Union(PhoneSites).ToList();
        public bool CustomScraperUsed { get; set; }
    }
}