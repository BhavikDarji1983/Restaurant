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

    public PublicMenuController(IPublicMenuService publicMenuService)
    {
        _publicMenuService = publicMenuService;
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
}
