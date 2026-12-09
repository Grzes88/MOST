# MOST API image. Build from the repository root (the context needs global.json, Directory.*.props and all projects):
#   docker build -f src/Most.Api/Dockerfile -t most-api .
# No secrets and no appsettings.Development.json in the image (.dockerignore); configuration comes from
# environment variables (Container App: Key Vault references, see infra/README.md).

# SDK matching global.json (11.0.1xx); the projects target net10.0.
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

# Restore first, so the layer is reused while only the code changes.
COPY global.json Directory.Build.props Directory.Packages.props ./
# Project files with their packages.lock.json: locked mode fails when a lock file does not match the projects.
COPY src/Directory.Build.props src/
COPY src/Most.Core/Most.Core.csproj src/Most.Core/packages.lock.json src/Most.Core/
COPY src/Most.Application/Most.Application.csproj src/Most.Application/packages.lock.json src/Most.Application/
COPY src/Most.Infrastructure/Most.Infrastructure.csproj src/Most.Infrastructure/packages.lock.json src/Most.Infrastructure/
COPY src/Most.Api/Most.Api.csproj src/Most.Api/packages.lock.json src/Most.Api/
RUN dotnet restore src/Most.Api/Most.Api.csproj --runtime linux-x64 --locked-mode

COPY src/ src/
RUN dotnet publish src/Most.Api/Most.Api.csproj \
      --configuration Release --runtime linux-x64 --self-contained false --no-restore \
      --output /app/publish -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS final
# Npgsql loads GSSAPI (Kerberos) on connect; without the library it logs an error on every new connection.
RUN apt-get update \
    && apt-get install --yes --no-install-recommends libgssapi-krb5-2 \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app

ENV ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_NOLOGO=true \
    DOTNET_CLI_TELEMETRY_OPTOUT=true
EXPOSE 8080

COPY --from=build /app/publish .

# Non-root user provided by the .NET images (UID 1654).
USER app
ENTRYPOINT ["dotnet", "Most.Api.dll"]
