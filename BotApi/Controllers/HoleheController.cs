using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/[controller]")]
public class HoleheController : ControllerBase
{
    private readonly HoleheService _holeheService;
    private readonly ILogger<HoleheController> _logger;

    public HoleheController(HoleheService holeheService, ILogger<HoleheController> logger)
    {
        _holeheService = holeheService;
        _logger = logger;
    }

    [HttpPost("lookup")]
    public async Task<ActionResult<HoleheResult>> LookupEmail([FromBody] EmailLookupRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Email))
            return BadRequest("Email is required");

        try
        {
            _logger.LogInformation($"Looking up email: {request.Email}");
            var result = await _holeheService.LookupEmailAsync(request.Email);
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError($"Error looking up email {request.Email}: {ex.Message}");
            return StatusCode(500, new { error = ex.Message });
        }
    }
}

public class EmailLookupRequest
{
    public string Email { get; set; }
}