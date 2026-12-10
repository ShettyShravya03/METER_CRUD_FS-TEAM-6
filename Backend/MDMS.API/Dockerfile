
# Build context: ./Backend
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY MDMS.Domain/MDMS.Domain.csproj MDMS.Domain/
COPY MDMS.Application/MDMS.Application.csproj MDMS.Application/
COPY MDMS.Infrastructure/MDMS.Infrastructure.csproj MDMS.Infrastructure/
COPY MDMS.API/MDMS.API.csproj MDMS.API/

RUN dotnet restore MDMS.API/MDMS.API.csproj

COPY MDMS.Domain/ MDMS.Domain/
COPY MDMS.Application/ MDMS.Application/
COPY MDMS.Infrastructure/ MDMS.Infrastructure/
COPY MDMS.API/ MDMS.API/

RUN dotnet publish MDMS.API/MDMS.API.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

# Install DejaVu fonts required by PDFsharp.
RUN apt-get update \
    && apt-get install -y --no-install-recommends fonts-dejavu-core \
    && rm -rf /var/lib/apt/lists/*

ENV ASPNETCORE_HTTP_PORTS=8080

COPY --from=build /app/publish .

USER $APP_UID
EXPOSE 8080

ENTRYPOINT ["dotnet", "MDMS.API.dll"]
