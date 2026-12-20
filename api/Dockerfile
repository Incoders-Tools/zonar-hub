# Zonar Hub API image. Build context: the api/ folder (Railway root directory `api`).
#   docker build -t zonar-hub-api api
# The container start (deploy/start.sh) applies pending migrations (`dotnet ZonarHub.ApiService.dll --migrate`) and
# starts the web host only when they succeed; a failed migration exits non-zero.

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first, from the project files only, so the package layer is cached across source changes.
COPY ZonarHub.Domain/ZonarHub.Domain.csproj ZonarHub.Domain/
COPY ZonarHub.Application/ZonarHub.Application.csproj ZonarHub.Application/
COPY ZonarHub.Infrastructure/ZonarHub.Infrastructure.csproj ZonarHub.Infrastructure/
COPY ZonarHub.ServiceDefaults/ZonarHub.ServiceDefaults.csproj ZonarHub.ServiceDefaults/
COPY ZonarHub.ApiService/ZonarHub.ApiService.csproj ZonarHub.ApiService/
RUN dotnet restore ZonarHub.ApiService/ZonarHub.ApiService.csproj

COPY ZonarHub.Domain/ ZonarHub.Domain/
COPY ZonarHub.Application/ ZonarHub.Application/
COPY ZonarHub.Infrastructure/ ZonarHub.Infrastructure/
COPY ZonarHub.ServiceDefaults/ ZonarHub.ServiceDefaults/
COPY ZonarHub.ApiService/ ZonarHub.ApiService/
RUN dotnet publish ZonarHub.ApiService/ZonarHub.ApiService.csproj \
    --configuration Release --no-restore --output /app /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_RUNNING_IN_CONTAINER=true
COPY --from=build /app .
COPY deploy/start.sh ./start.sh

# Non-root user shipped with the official .NET images.
USER $APP_UID
EXPOSE 8080

# start.sh binds ASPNETCORE_HTTP_PORTS to PORT (else 8080) on every IPv4 and IPv6 interface (Railway private
# networking is IPv6). A custom start command replaces CMD as a whole and would skip the migration.
CMD ["sh", "/app/start.sh"]
