# syntax=docker/dockerfile:1
# Altum Morada — API (ASP.NET Core 10). Contexto de build: backend/

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# Restore em camada própria (cache): apenas arquivos de projeto e versões centralizadas.
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/AltumMorada.Domain/AltumMorada.Domain.csproj src/AltumMorada.Domain/
COPY src/AltumMorada.Application/AltumMorada.Application.csproj src/AltumMorada.Application/
COPY src/AltumMorada.Infrastructure/AltumMorada.Infrastructure.csproj src/AltumMorada.Infrastructure/
COPY src/AltumMorada.API/AltumMorada.API.csproj src/AltumMorada.API/
RUN dotnet restore src/AltumMorada.API/AltumMorada.API.csproj
COPY src/ src/
RUN dotnet publish src/AltumMorada.API/AltumMorada.API.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_gcServer=0 \
    STORAGE_ROOT=/data/storage
RUN mkdir -p /data/storage && chown -R $APP_UID /data/storage
COPY --from=build /app/publish .
USER $APP_UID
EXPOSE 8080
HEALTHCHECK --interval=15s --timeout=6s --start-period=30s --retries=5 CMD ["dotnet", "AltumMorada.API.dll", "--healthcheck"]
ENTRYPOINT ["dotnet", "AltumMorada.API.dll"]
