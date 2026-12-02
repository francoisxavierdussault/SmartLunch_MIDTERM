# Stage 1: Build & publish
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY SmartLunch/SmartLunch.csproj SmartLunch/
RUN dotnet restore SmartLunch/SmartLunch.csproj

COPY SmartLunch/ SmartLunch/
RUN dotnet publish SmartLunch/SmartLunch.csproj -c Release -o /app/publish --no-restore

# Stage 2: Runtime
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

# Persistent SQLite directory (mount a volume to /data on Railway / Render / Azure Container Apps)
RUN mkdir -p /data

COPY --from=build /app/publish .

ENV ASPNETCORE_ENVIRONMENT=Production
ENV ConnectionStrings__DefaultConnection="Data Source=/data/smartlunch.db"
ENV PORT=8080

EXPOSE 8080

# Respect dynamic $PORT provided by Render, Railway, Fly.io, or Azure Container Apps
ENTRYPOINT ["sh", "-c", "ASPNETCORE_URLS=\"http://0.0.0.0:${PORT:-8080}\" exec dotnet SmartLunch.dll"]
