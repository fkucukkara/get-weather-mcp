# syntax=docker/dockerfile:1
# Build context is the repository root: docker build -t get-weather-mcp .

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/GetWeatherMCP/GetWeatherMCP.csproj src/GetWeatherMCP/
RUN dotnet restore src/GetWeatherMCP/GetWeatherMCP.csproj
COPY src/GetWeatherMCP/ src/GetWeatherMCP/
RUN dotnet publish src/GetWeatherMCP/GetWeatherMCP.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS final
WORKDIR /app
COPY --from=build /app .
# TLS terminates at the Container Apps ingress; honour X-Forwarded-* headers.
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_FORWARDEDHEADERS_ENABLED=true
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "GetWeatherMCP.dll"]
