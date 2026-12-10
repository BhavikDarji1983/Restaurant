namespace RestaurantOrdering.Application.Features.System;

public sealed record SystemInfoDto(
    string Service,
    string Version,
    string Environment,
    DateTimeOffset UtcTime);
