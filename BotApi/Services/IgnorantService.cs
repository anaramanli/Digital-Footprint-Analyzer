using System.Diagnostics;

public class IgnorantService
{
    private readonly string _containerName = "ignorant-container";

    public async Task<IgnorantResult> LookupPhoneAsync(string countryCode, string phoneNumber)
    {
        if (string.IsNullOrWhiteSpace(countryCode) || string.IsNullOrWhiteSpace(phoneNumber))
            throw new ArgumentException("Country code and phone number cannot be empty");

        var psi = new ProcessStartInfo
        {
            FileName = "docker",
            Arguments = $"exec -i {_containerName} ignorant {countryCode} {phoneNumber}",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var process = Process.Start(psi);
        if (process == null)
            throw new InvalidOperationException("Failed to start ignorant process.");

        string output = await process.StandardOutput.ReadToEndAsync();
        string error = await process.StandardError.ReadToEndAsync();
        await Task.Run(() => process.WaitForExit());

        if (process.ExitCode != 0)
            throw new InvalidOperationException($"Ignorant failed: {error}");

        return ParseOutput(countryCode, phoneNumber, output);
    }

    private IgnorantResult ParseOutput(string countryCode, string phoneNumber, string output)
    {
        var result = new IgnorantResult
        {
            CountryCode = countryCode,
            PhoneNumber = phoneNumber
        };

        var lines = output.Split('\n').Where(l => !string.IsNullOrWhiteSpace(l)).ToList();

        foreach (var line in lines)
        {
            // Skip advertising, formatting, and metadata lines
            if (line.Contains("Twitter") || line.Contains("Github") || line.Contains("BTC") ||
                line.Contains("****") || line.Contains("\u001b[") || line.Contains("websites checked") ||
                line.Contains("Phone number") || line.Contains("Rate limit") ||
                line.Contains("Not used") || line.Contains("used") && line.Contains("["))
                continue;

            if (line.Contains("[+]"))
            {
                var website = line.Replace("[+]", "").Trim();
                result.Found.Add(website);
            }
            else if (line.Contains("[-]"))
            {
                var website = line.Replace("[-]", "").Trim();
                result.NotFound.Add(website);
            }
            else if (line.Contains("[x]"))
            {
                var website = line.Replace("[x]", "").Trim();
                result.RateLimit.Add(website);
            }
        }

        result.Total = result.Found.Count + result.NotFound.Count + result.RateLimit.Count;
        return result;
    }
}

public class IgnorantResult
{
    public string CountryCode { get; set; }
    public string PhoneNumber { get; set; }
    public List<string> Found { get; set; } = new();
    public List<string> NotFound { get; set; } = new();
    public List<string> RateLimit { get; set; } = new();
    public int Total { get; set; }
}