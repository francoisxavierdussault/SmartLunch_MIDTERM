FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY SmartLunch/SmartLunch.csproj SmartLunch/
RUN dotnet restore SmartLunch/SmartLunch.csproj

COPY SmartLunch/ SmartLunch/
RUN dotnet publish SmartLunch/SmartLunch.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

RUN mkdir -p /data

COPY --from=build /app/publish .

ENV ASPNETCORE_ENVIRONMENT=Production
ENV ConnectionStrings__DefaultConnection="Data Source=/data/smartlunch.db"
ENV PORT=8080

EXPOSE 8080

ENTRYPOINT ["sh", "-c", "ASPNETCORE_URLS=\"http://0.0.0.0:${PORT:-8080}\" exec dotnet SmartLunch.dll"]
