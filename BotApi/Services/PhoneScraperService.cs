using BotApi.Models;
using System.Diagnostics;
using System.Text.Json;

public class PhoneScraperService
{
    private readonly ILogger<PhoneScraperService> _logger;

    public PhoneScraperService(ILogger<PhoneScraperService> logger)
    {
        _logger = logger;
    }

    public async Task<PhoneScraperResult> SearchPhoneAsync(string phoneNumber, string countryCode = "")
    {
        if (string.IsNullOrWhiteSpace(phoneNumber))
            throw new ArgumentException("Phone number cannot be empty");

        var psi = new ProcessStartInfo
        {
            FileName = "docker",
            Arguments = $"run advanced-phone-scraper:latest \"{phoneNumber}\" \"{countryCode}\"",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var process = Process.Start(psi);
        if (process == null)
            throw new InvalidOperationException("Failed to start phone scraper process.");

        string output = await process.StandardOutput.ReadToEndAsync();
        string error = await process.StandardError.ReadToEndAsync();
        await Task.Run(() => process.WaitForExit());

        if (process.ExitCode != 0)
            throw new InvalidOperationException($"Phone scraper failed: {error}");

        var result = JsonSerializer.Deserialize<PhoneScraperResult>(output);
        return result;
    }
}