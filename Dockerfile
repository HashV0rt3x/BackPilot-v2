# --------------------
# Build Stage
# --------------------
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build-env
WORKDIR /app

COPY ./Backup/Backup.csproj ./Backup/
COPY ./Backup.Domain/Backup.Domain.csproj ./Backup.Domain/
COPY ./Backup.DataAccess/Backup.DataAccess.csproj ./Backup.DataAccess/
COPY ./Backup.Service/Backup.Service.csproj ./Backup.Service/
RUN dotnet restore ./Backup/Backup.csproj

COPY . .
WORKDIR "/app/Backup"
RUN dotnet publish "Backup.csproj" -o /app/build -c Release

# --------------------
# Runtime Stage
# --------------------
FROM mcr.microsoft.com/dotnet/aspnet:9.0
WORKDIR /app

ENV TZ="Asia/Tashkent"

EXPOSE 4001

# Install PostgreSQL 17 client
RUN apt-get update && \
    apt-get install -y --no-install-recommends wget gnupg && \
    wget -qO /etc/apt/trusted.gpg.d/pgdg.asc https://www.postgresql.org/media/keys/ACCC4CF8.asc && \
    echo "deb http://apt.postgresql.org/pub/repos/apt $(. /etc/os-release && echo $VERSION_CODENAME)-pgdg main" > /etc/apt/sources.list.d/pgdg.list && \
    apt-get update && \
    apt-get install -y --no-install-recommends postgresql-client-17 && \
    rm -rf /var/lib/apt/lists/*

COPY --from=build-env /app/build .
# Entrypointni o‘zgartiring
# ENTRYPOINT ["dotnet", "Backup.dll", "--urls=http://0.0.0.0:4001"]
ENTRYPOINT ["/bin/sh", "-c", "set -e; echo 'Starting application...'; [ -f /secrets/credentials ] && { echo 'Loading credentials...'; set -a; . /secrets/credentials; set +a; } || echo 'No credentials file found'; exec dotnet Backup.dll --urls=http://0.0.0.0:4001"]