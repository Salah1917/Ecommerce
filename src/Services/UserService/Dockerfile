# Stage 1: Build Setup
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY *.sln ./
# 1. Copy the project file into a nested 'src' directory inside the container
COPY src/*.csproj ./src/
COPY nuget.config ./
RUN dotnet restore ./src/*.csproj

# 2. Copy all remaining code files into that same nested 'src' directory
COPY src/ ./src/

# 3. Explicitly move into that nested folder where the .csproj now lives
WORKDIR /src/src
RUN dotnet publish *.csproj -c Release -o /app/publish /p:UseAppHost=false

# Stage 2: Clean Runtime environment
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .

ENTRYPOINT ["dotnet", "UserService.Api.dll"]