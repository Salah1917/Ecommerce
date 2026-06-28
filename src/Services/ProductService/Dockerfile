FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY *.sln ./

COPY src/*.csproj ./src/
COPY nuget.config ./
RUN dotnet restore ./src/*.csproj

COPY src/ ./src/

# Step into the folder containing the .csproj
WORKDIR /src/src
RUN dotnet publish *.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .

ENTRYPOINT ["dotnet", "ProductService.Api.dll"]