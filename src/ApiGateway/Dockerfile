# syntax=docker/dockerfile:1

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.props Directory.Packages.props global.json NuGet.config ./
COPY src/BuildingBlocks ./src/BuildingBlocks
COPY src/ApiGateway ./src/ApiGateway

RUN dotnet restore src/ApiGateway/ApiGateway.csproj
RUN dotnet publish src/ApiGateway/ApiGateway.csproj \
    -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

ENV ASPNETCORE_URLS=http://+:8080 \
    DOTNET_RUNNING_IN_CONTAINER=true

EXPOSE 8080

COPY --from=build /app/publish .

HEALTHCHECK --interval=15s --timeout=5s --retries=10 --start-period=20s \
    CMD curl -fsS http://localhost:8080/ready || exit 1

ENTRYPOINT ["dotnet", "ApiGateway.dll"]
