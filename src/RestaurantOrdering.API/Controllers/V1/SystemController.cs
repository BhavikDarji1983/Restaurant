using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using RestaurantOrdering.Application.Features.System;

namespace RestaurantOrdering.API.Controllers.V1;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/system")]
public sealed class SystemController : ControllerBase
{
    private readonly IHostEnvironment _environment;
    private readonly TimeProvider _timeProvider;

    public SystemController(IHostEnvironment environment, TimeProvider timeProvider)
    {
        _environment = environment;
        _timeProvider = timeProvider;
    }

    [HttpGet("info")]
    [ProducesResponseType(typeof(SystemInfoDto), StatusCodes.Status200OK)]
    public ActionResult<SystemInfoDto> GetInfo()
    {
        var version = typeof(SystemController).Assembly.GetName().Version?.ToString() ?? "1.0.0";
        var dto = new SystemInfoDto(
            Service: "RestaurantOrdering.API",
            Version: version,
            Environment: _environment.EnvironmentName,
            UtcTime: _timeProvider.GetUtcNow());

        return Ok(dto);
    }
}
