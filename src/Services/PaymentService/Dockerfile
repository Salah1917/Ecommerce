# Stage 1: Build Setup
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY *.sln ./

COPY src/*.csproj ./src/
COPY nuget.config ./
RUN dotnet restore ./src/*.csproj

COPY src/ ./src/

WORKDIR /src/src
RUN dotnet publish *.csproj -c Release -o /app/publish /p:UseAppHost=false

# Stage 2: Clean Runtime environment
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .

# 👇 FIXED: Points to your exact output binary name
ENTRYPOINT ["dotnet", "PaymentService.Api.dll"]