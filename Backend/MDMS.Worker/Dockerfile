# Build context: ./Backend  (see docker-compose.yml)
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY MDMS.Domain/MDMS.Domain.csproj MDMS.Domain/
COPY MDMS.Application/MDMS.Application.csproj MDMS.Application/
COPY MDMS.Infrastructure/MDMS.Infrastructure.csproj MDMS.Infrastructure/
COPY MDMS.Worker/MDMS.Worker.csproj MDMS.Worker/
RUN dotnet restore MDMS.Worker/MDMS.Worker.csproj

COPY MDMS.Domain/ MDMS.Domain/
COPY MDMS.Application/ MDMS.Application/
COPY MDMS.Infrastructure/ MDMS.Infrastructure/
COPY MDMS.Worker/ MDMS.Worker/
RUN dotnet publish MDMS.Worker/MDMS.Worker.csproj -c Release -o /app/publish --no-restore

# MDMS.Infrastructure references the ASP.NET Core shared framework, so the
# Worker needs the aspnet runtime image (not dotnet/runtime).
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "MDMS.Worker.dll"]
