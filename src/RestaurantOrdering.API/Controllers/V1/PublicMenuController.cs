using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantOrdering.Application.Features.Menu;

namespace RestaurantOrdering.API.Controllers.V1;

[ApiController]
[ApiVersion("1.0")]
[AllowAnonymous]
[Route("api/v{version:apiVersion}/public/menu")]
public sealed class PublicMenuController : ControllerBase
{
    private readonly IPublicMenuService _publicMenuService;
    private readonly IMenuBrochureService _brochureService;

    public PublicMenuController(
        IPublicMenuService publicMenuService,
        IMenuBrochureService brochureService)
    {
        _publicMenuService = publicMenuService;
        _brochureService = brochureService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PublicMenuResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<PublicMenuResponseDto>> GetPublicMenu(
        [FromQuery] string? search,
        [FromQuery] Guid? categoryId,
        [FromQuery] bool? vegetarianOnly,
        [FromQuery] bool? veganOnly,
        [FromQuery] bool? glutenFreeOnly,
        CancellationToken cancellationToken)
    {
        var sessionToken = Request.Headers[PublicQrSessionsController.SessionHeaderName].FirstOrDefault()
            ?? string.Empty;

        var menu = await _publicMenuService.GetPublicMenuAsync(
            sessionToken,
            search,
            categoryId,
            vegetarianOnly,
            veganOnly,
            glutenFreeOnly,
            cancellationToken);

        return Ok(menu);
    }

    [HttpGet("brochure")]
    [ProducesResponseType(typeof(PublicBrochureDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PublicBrochureDto>> GetPublicBrochure(CancellationToken cancellationToken)
    {
        var sessionToken = Request.Headers[PublicQrSessionsController.SessionHeaderName].FirstOrDefault()
            ?? string.Empty;

        var brochure = await _brochureService.GetPublicBrochureAsync(sessionToken, cancellationToken);
        return brochure is null ? NotFound() : Ok(brochure);
    }
}
