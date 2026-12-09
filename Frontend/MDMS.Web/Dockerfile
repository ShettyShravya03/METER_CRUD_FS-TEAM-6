# Build context: ./Frontend  (see docker-compose.yml)
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY MDMS.Web/MDMS.Web.csproj MDMS.Web/
RUN dotnet restore MDMS.Web/MDMS.Web.csproj

COPY MDMS.Web/ MDMS.Web/
RUN dotnet publish MDMS.Web/MDMS.Web.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
COPY --from=build /app/publish .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "MDMS.Web.dll"]
