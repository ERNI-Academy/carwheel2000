# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS restore
RUN apt-get update && apt-get install -y --no-install-recommends libsqlite3-dev && rm -rf /var/lib/apt/lists/*
WORKDIR /source
COPY src/CarWheel2000/CarWheel2000.csproj src/CarWheel2000/
COPY tests/CarWheel2000.Tests/CarWheel2000.Tests.csproj tests/CarWheel2000.Tests/
RUN dotnet restore tests/CarWheel2000.Tests/CarWheel2000.Tests.csproj

FROM restore AS build
COPY src/CarWheel2000/ src/CarWheel2000/
COPY tests/CarWheel2000.Tests/ tests/CarWheel2000.Tests/
RUN dotnet build src/CarWheel2000/CarWheel2000.csproj --configuration Release --no-restore

FROM build AS test
RUN dotnet test tests/CarWheel2000.Tests/CarWheel2000.Tests.csproj --configuration Release --no-restore --logger "console;verbosity=normal"

FROM build AS publish
RUN dotnet publish src/CarWheel2000/CarWheel2000.csproj --configuration Release --no-restore --output /published /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
RUN apt-get update && apt-get install -y --no-install-recommends libsqlite3-dev && rm -rf /var/lib/apt/lists/*
WORKDIR /app
RUN mkdir -p /app/data && chown -R app:app /app
COPY --from=publish --chown=app:app /published .
USER app
ENV ASPNETCORE_URLS=http://+:8080 \
    CARWHEEL_DB_PATH=/app/data/carwheel.db \
    CARWHEEL_RESERVATION_TTL_SECONDS=90 \
    CARWHEEL_SWEEP_SECONDS=5
EXPOSE 8080
ENTRYPOINT ["dotnet", "CarWheel2000.dll"]
