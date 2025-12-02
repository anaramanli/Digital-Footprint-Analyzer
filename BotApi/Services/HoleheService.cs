using System.Diagnostics;

public class HoleheService
{
    private readonly string _containerName = "holehe-container";

    public async Task<HoleheResult> LookupEmailAsync(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
            throw new ArgumentException("Email cannot be empty", nameof(email));

        var psi = new ProcessStartInfo
        {
            FileName = "docker",
            Arguments = $"exec -i {_containerName} holehe {email}",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var process = Process.Start(psi);
        if (process == null)
            throw new InvalidOperationException("Failed to start holehe process.");

        string output = await process.StandardOutput.ReadToEndAsync();
        string error = await process.StandardError.ReadToEndAsync();
        await Task.Run(() => process.WaitForExit());

        if (process.ExitCode != 0)
            throw new InvalidOperationException($"Holehe failed: {error}");

        return ParseOutput(email, output);
    }

    private HoleheResult ParseOutput(string email, string output)
    {
        var result = new HoleheResult { Email = email };
        var lines = output.Split('\n').Where(l => !string.IsNullOrWhiteSpace(l)).ToList();

        foreach (var line in lines)
        {
            // Skip advertising, formatting, and metadata lines
            if (line.Contains("Twitter") || line.Contains("Github") || line.Contains("BTC") ||
                line.Contains("****") || line.Contains("\u001b[") || line.Contains("websites checked") ||
                line.Contains("Email used") || line.Contains("Rate limit"))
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

public class HoleheResult
{
    public string Email { get; set; }
    public List<string> Found { get; set; } = new();
    public List<string> NotFound { get; set; } = new();
    public List<string> RateLimit { get; set; } = new();
    public int Total { get; set; }
}