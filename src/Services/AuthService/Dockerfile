# Stage 1: Build Setup
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
# Use a neutral build folder name so it doesn't conflict with your inner 'src' folder
WORKDIR /build

# 1. Copy the solution file first
COPY *.sln ./

# 2. Copy the project file into a folder matching your local 'src' directory name
COPY src/*.csproj ./src/
COPY nuget.config ./

# 3. Restore dependencies using the Solution file context
RUN dotnet restore *.sln

# 4. Copy all remaining code files into the 'src' directory
COPY src/ ./src/

# 5. Step explicitly into the project directory and publish
WORKDIR /build/src
RUN dotnet publish *.csproj -c Release -o /app/publish /p:UseAppHost=false

# Stage 2: Clean Runtime environment
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .

ENTRYPOINT ["dotnet", "AuthService.Api.dll"]