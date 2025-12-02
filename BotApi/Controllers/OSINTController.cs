using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/[controller]")]
public class OsintController : ControllerBase
{
    private readonly HoleheService _holeheService;
    private readonly IgnorantService _ignorantService;
    private readonly ILogger<OsintController> _logger;

    public OsintController(HoleheService holeheService, IgnorantService ignorantService, ILogger<OsintController> logger)
    {
        _holeheService = holeheService;
        _ignorantService = ignorantService;
        _logger = logger;
    }

    [HttpPost("profile")]
    public async Task<ActionResult<OsintProfileResponse>> SearchProfile([FromBody] OsintProfileRequest request)
    {
        var response = new OsintProfileResponse();

        // Search email if provided
        if (!string.IsNullOrWhiteSpace(request.Email))
        {
            try
            {
                _logger.LogInformation($"Searching email: {request.Email}");
                var emailResult = await _holeheService.LookupEmailAsync(request.Email);
                response.Email = new EmailResult
                {
                    Address = request.Email,
                    Success = true,
                    Found = emailResult.Found,
                    NotFound = emailResult.NotFound,
                    RateLimit = emailResult.RateLimit,
                    Total = emailResult.Total
                };
            }
            catch (Exception ex)
            {
                _logger.LogError($"Email search failed: {ex.Message}");
                response.Email = new EmailResult
                {
                    Address = request.Email,
                    Success = false,
                    Error = ex.Message
                };
            }
        }

        // Search phone if provided
        if (!string.IsNullOrWhiteSpace(request.CountryCode) && !string.IsNullOrWhiteSpace(request.PhoneNumber))
        {
            try
            {
                _logger.LogInformation($"Searching phone: {request.CountryCode} {request.PhoneNumber}");
                var phoneResult = await _ignorantService.LookupPhoneAsync(request.CountryCode, request.PhoneNumber);
                response.Phone = new PhoneResult
                {
                    CountryCode = request.CountryCode,
                    PhoneNumber = request.PhoneNumber,
                    Success = true,
                    Found = phoneResult.Found,
                    NotFound = phoneResult.NotFound,
                    RateLimit = phoneResult.RateLimit,
                    Total = phoneResult.Total
                };
            }
            catch (Exception ex)
            {
                _logger.LogError($"Phone search failed: {ex.Message}");
                response.Phone = new PhoneResult
                {
                    CountryCode = request.CountryCode,
                    PhoneNumber = request.PhoneNumber,
                    Success = false,
                    Error = ex.Message
                };
            }
        }

        response.SearchTime = DateTime.UtcNow;
        return Ok(response);
    }
}

public class OsintProfileRequest
{
    public string Email { get; set; }
    public string CountryCode { get; set; }
    public string PhoneNumber { get; set; }
}

public class OsintProfileResponse
{
    public EmailResult Email { get; set; }
    public PhoneResult Phone { get; set; }
    public DateTime SearchTime { get; set; }
}

public class EmailResult
{
    public string Address { get; set; }
    public bool Success { get; set; }
    public List<string> Found { get; set; } = new();
    public List<string> NotFound { get; set; } = new();
    public List<string> RateLimit { get; set; } = new();
    public int Total { get; set; }
    public string Error { get; set; }
}

public class PhoneResult
{
    public string CountryCode { get; set; }
    public string PhoneNumber { get; set; }
    public bool Success { get; set; }
    public List<string> Found { get; set; } = new();
    public List<string> NotFound { get; set; } = new();
    public List<string> RateLimit { get; set; } = new();
    public int Total { get; set; }
    public string Error { get; set; }
}