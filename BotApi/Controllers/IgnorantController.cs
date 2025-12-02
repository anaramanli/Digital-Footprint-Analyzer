using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/[controller]")]
public class IgnorantController : ControllerBase
{
    private readonly IgnorantService _ignorantService;
    private readonly ILogger<IgnorantController> _logger;

    public IgnorantController(IgnorantService ignorantService, ILogger<IgnorantController> logger)
    {
        _ignorantService = ignorantService;
        _logger = logger;
    }

    [HttpPost("lookup")]
    public async Task<ActionResult<IgnorantResult>> LookupPhone([FromBody] PhoneLookupRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.CountryCode) || string.IsNullOrWhiteSpace(request.PhoneNumber))
            return BadRequest("Country code and phone number are required");

        try
        {
            _logger.LogInformation($"Looking up phone: {request.CountryCode} {request.PhoneNumber}");
            var result = await _ignorantService.LookupPhoneAsync(request.CountryCode, request.PhoneNumber);
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError($"Error looking up phone {request.CountryCode} {request.PhoneNumber}: {ex.Message}");
            return StatusCode(500, new { error = ex.Message });
        }
    }
}

public class PhoneLookupRequest
{
    public string CountryCode { get; set; }
    public string PhoneNumber { get; set; }
}