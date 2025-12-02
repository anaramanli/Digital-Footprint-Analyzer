using Microsoft.AspNetCore.Mvc;
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace BotApi.Controllers
{
    [ApiController]
    [Route("api/sherlock")]
    public class SherlockController : ControllerBase
    {
        private readonly string _sherlockPath = @"C:\Users\anar.amanlı\sherlock";

        /// <summary>
        /// Sherlock Username Search
        /// </summary>
        [HttpGet("search/{username}")]
        public async Task<IActionResult> SearchUsername(string username)
        {
            if (string.IsNullOrWhiteSpace(username))
                return BadRequest(new { error = "Username cannot be empty." });

            var cleanedUsername = Regex.Replace(username, @"\s+", "");

            try
            {
                var sherlockResults = await RunSherlockSearch(cleanedUsername);
                var riskAssessment = AssessRiskFromSherlock(sherlockResults);

                return Ok(new
                {
                    search_query = username,
                    search_timestamp = DateTime.UtcNow,
                    source = "Sherlock",
                    found_accounts = sherlockResults.FoundAccounts.Count,
                    risk_score = riskAssessment.RiskScore,
                    risk_level = riskAssessment.RiskLevel,
                    accounts = sherlockResults.FoundAccounts
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = $"Sherlock search failed: {ex.Message}. Make sure Python is installed and the sherlock path is correct." });
            }
        }

        // --- HELPER METHODS ---

        private async Task<SherlockSearchResult> RunSherlockSearch(string username)
        {
            var result = new SherlockSearchResult();

            try
            {
                var processInfo = new ProcessStartInfo
                {
                    FileName = "python",
                    Arguments = $"-m sherlock_project {username} --print-found --timeout 10",
                    WorkingDirectory = _sherlockPath,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };

                using (var process = Process.Start(processInfo))
                {
                    // 300 second (5 minute) timeout for Sherlock search
                    if (!process.WaitForExit(300000))
                    {
                        process.Kill();
                        throw new TimeoutException("Sherlock search timed out after 120 seconds");
                    }

                    string output = await process.StandardOutput.ReadToEndAsync();
                    string errorOutput = await process.StandardError.ReadToEndAsync();

                    if (!string.IsNullOrEmpty(errorOutput))
                    {
                        System.Diagnostics.Debug.WriteLine($"Sherlock Error: {errorOutput}");
                    }

                    // Parse text output
                    // Format: [+] PlatformName: URL
                    var lines = output.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);

                    foreach (var line in lines)
                    {
                        if (line.StartsWith("[+]"))
                        {
                            // Extract platform and URL from "[+] PlatformName: URL"
                            var content = line.Substring(4).Trim(); // Remove "[+] "

                            var colonIndex = content.IndexOf(':');
                            if (colonIndex > 0)
                            {
                                var platform = content.Substring(0, colonIndex).Trim();
                                var url = content.Substring(colonIndex + 1).Trim();

                                result.FoundAccounts.Add(new SherlockAccount
                                {
                                    Platform = platform,
                                    Url = url,
                                    Found = true
                                });
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Sherlock Exception: {ex.Message}");
                throw new Exception($"Error running Sherlock: {ex.Message}");
            }

            return result;
        }

        private RiskAssessment AssessRiskFromSherlock(SherlockSearchResult results)
        {
            var assessment = new RiskAssessment();

            var highRiskPlatforms = new[] { "GitHub", "LinkedIn", "Email", "Twitter", "Facebook", "Stack Overflow" };
            var mediumRiskPlatforms = new[] { "Reddit", "Medium", "DeviantArt", "GitLab", "Bitbucket" };

            foreach (var account in results.FoundAccounts)
            {
                if (highRiskPlatforms.Any(p => account.Platform.Contains(p, StringComparison.OrdinalIgnoreCase)))
                    assessment.RiskScore += 8;
                else if (mediumRiskPlatforms.Any(p => account.Platform.Contains(p, StringComparison.OrdinalIgnoreCase)))
                    assessment.RiskScore += 5;
                else
                    assessment.RiskScore += 3;
            }

            assessment.RiskLevel = assessment.RiskScore switch
            {
                >= 30 => "CRITICAL",
                >= 20 => "HIGH",
                >= 10 => "MEDIUM",
                > 0 => "LOW",
                _ => "NONE"
            };

            return assessment;
        }
    }

    // --- MODELS ---

    public class SherlockSearchResult
    {
        public List<SherlockAccount> FoundAccounts { get; set; } = new();
    }

    public class SherlockAccount
    {
        public string Platform { get; set; }
        public string Url { get; set; }
        public bool Found { get; set; }
    }

    public class RiskAssessment
    {
        public int RiskScore { get; set; }
        public string RiskLevel { get; set; }
    }
}