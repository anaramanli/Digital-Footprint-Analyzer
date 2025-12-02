using BotApi.Models;
using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/[controller]")]
public class PhoneScraperController : ControllerBase
{
    private readonly PhoneScraperService _phoneScraperService;
    private readonly ILogger<PhoneScraperController> _logger;

    public PhoneScraperController(PhoneScraperService phoneScraperService, ILogger<PhoneScraperController> logger)
    {
        _phoneScraperService = phoneScraperService;
        _logger = logger;
    }

    [HttpPost("search")]
    public async Task<ActionResult<PhoneScraperResult>> SearchPhone([FromBody] PhoneSearchRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.PhoneNumber))
            return BadRequest("Phone number is required");

        try
        {
            _logger.LogInformation($"Phone scraper search: {request.PhoneNumber}");
            var result = await _phoneScraperService.SearchPhoneAsync(request.PhoneNumber, request.CountryCode);
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError($"Error: {ex.Message}");
            return StatusCode(500, new { error = ex.Message });
        }
    }
}

public class PhoneSearchRequest
{
    public string PhoneNumber { get; set; }
    public string CountryCode { get; set; } = "";
}