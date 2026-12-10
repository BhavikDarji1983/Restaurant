FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY Directory.Build.props ./
COPY RestaurantOrdering.sln ./
COPY src/RestaurantOrdering.Domain/RestaurantOrdering.Domain.csproj src/RestaurantOrdering.Domain/
COPY src/RestaurantOrdering.Application/RestaurantOrdering.Application.csproj src/RestaurantOrdering.Application/
COPY src/RestaurantOrdering.Infrastructure/RestaurantOrdering.Infrastructure.csproj src/RestaurantOrdering.Infrastructure/
COPY src/RestaurantOrdering.API/RestaurantOrdering.API.csproj src/RestaurantOrdering.API/

RUN dotnet restore src/RestaurantOrdering.API/RestaurantOrdering.API.csproj

COPY src/ src/
RUN dotnet publish src/RestaurantOrdering.API/RestaurantOrdering.API.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080

COPY --from=build /app/publish .
RUN mkdir -p /app/uploads && chown -R $APP_UID:$APP_UID /app /app/uploads
USER $APP_UID

ENTRYPOINT ["dotnet", "RestaurantOrdering.API.dll"]
