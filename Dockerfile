# Standalone image that runs MigrationRunner against MIGRATION_DATABASE_URL
# (or DATABASE_URL fallback). Used two ways:
#  1. Pulled in by code829-backend's multi-stage build to embed MigrationRunner
#     into the backend runtime image (auto-migrate on api boot).
#  2. Run directly: `docker run --rm -e DATABASE_URL=... ghcr.io/sidppatel/code829-db:latest`

FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build
WORKDIR /src

COPY EventPlatform.Db.slnx ./
COPY src/Db/Db.csproj                                       ./src/Db/
COPY src/MigrationRunner/MigrationRunner.csproj             ./src/MigrationRunner/
COPY src/SchemaSnapshot/SchemaSnapshot.csproj               ./src/SchemaSnapshot/
COPY tests/SchemaTests/SchemaTests.csproj                   ./tests/SchemaTests/

RUN dotnet restore src/MigrationRunner/MigrationRunner.csproj

COPY . .

RUN dotnet publish src/MigrationRunner -c Release -o /app/migrate \
    --no-restore -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/runtime:10.0-alpine AS runtime
WORKDIR /app
COPY --from=build /app/migrate /app/migrate
ENTRYPOINT ["dotnet", "/app/migrate/MigrationRunner.dll"]
