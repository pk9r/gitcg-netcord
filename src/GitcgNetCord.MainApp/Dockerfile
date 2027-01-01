# See https://aka.ms/customizecontainer to learn how to customize your debug container and how Visual Studio uses this Dockerfile to build your images for faster debugging.

# This stage is used when running from VS in fast mode (Default for Debug configuration)
FROM mcr.microsoft.com/dotnet/aspnet:11.0-alpine AS base
RUN apk add --no-cache curl
USER $APP_UID
WORKDIR /app
EXPOSE 8080
EXPOSE 8081


# This stage is used to build the service project
FROM mcr.microsoft.com/dotnet/sdk:11.0-alpine AS build
ARG BUILD_CONFIGURATION=Release
ARG APP_VERSION
WORKDIR /src
COPY ["Directory.Packages.props", "."]
COPY ["src/GitcgNetCord.MainApp/GitcgNetCord.MainApp.csproj", "src/GitcgNetCord.MainApp/"]
COPY ["src/GitcgEngine/GitcgEngine.csproj", "src/GitcgEngine/"]
COPY ["src/GitcgNetCord.Core/GitcgNetCord.Core.csproj", "src/GitcgNetCord.Core/"]
COPY ["src/GitcgSharp.Shared/GitcgSharp.Shared.csproj", "src/GitcgSharp.Shared/"]
COPY ["src/HoyolabHttpClient/HoyolabHttpClient.csproj", "src/HoyolabHttpClient/"]
COPY ["src/GitcgSkia/GitcgSkia.csproj", "src/GitcgSkia/"]
COPY ["src/ServiceDefaults/ServiceDefaults.csproj", "src/ServiceDefaults/"]
COPY ["src/SharedUtils/SharedUtils.csproj", "src/SharedUtils/"]
RUN dotnet restore "./src/GitcgNetCord.MainApp/GitcgNetCord.MainApp.csproj"
COPY . .
WORKDIR "/src/src/GitcgNetCord.MainApp"
RUN dotnet build "./GitcgNetCord.MainApp.csproj" -c $BUILD_CONFIGURATION --no-restore -o /app/build ${APP_VERSION:+-p:InformationalVersion="$APP_VERSION"}

# This stage is used to publish the service project to be copied to the final stage
FROM build AS publish
ARG BUILD_CONFIGURATION=Release
ARG APP_VERSION
RUN dotnet publish "./GitcgNetCord.MainApp.csproj" -c $BUILD_CONFIGURATION --no-restore -o /app/publish /p:UseAppHost=false ${APP_VERSION:+-p:InformationalVersion="$APP_VERSION"}

# This stage is used in production or when running from VS in regular mode (Default when not using the Debug configuration)
FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
HEALTHCHECK --interval=30s --timeout=5s --start-period=45s --retries=3 \
    CMD curl -fsS http://127.0.0.1:8080/health >/dev/null || exit 1
ENTRYPOINT ["dotnet", "GitcgNetCord.MainApp.dll"]