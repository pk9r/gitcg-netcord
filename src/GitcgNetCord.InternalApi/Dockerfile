FROM mcr.microsoft.com/dotnet/aspnet:11.0-alpine AS base
RUN apk add --no-cache curl
USER $APP_UID
WORKDIR /app
EXPOSE 8080
EXPOSE 8081

FROM mcr.microsoft.com/dotnet/sdk:11.0-alpine AS build
ARG BUILD_CONFIGURATION=Release
ARG APP_VERSION
WORKDIR /src
COPY ["Directory.Packages.props", "."]
COPY ["src/GitcgNetCord.InternalApi/GitcgNetCord.InternalApi.csproj", "src/GitcgNetCord.InternalApi/"]
COPY ["src/GitcgNetCord.Core/GitcgNetCord.Core.csproj", "src/GitcgNetCord.Core/"]
COPY ["src/GitcgSharp.Shared/GitcgSharp.Shared.csproj", "src/GitcgSharp.Shared/"]
COPY ["src/HoyolabHttpClient/HoyolabHttpClient.csproj", "src/HoyolabHttpClient/"]
COPY ["src/ServiceDefaults/ServiceDefaults.csproj", "src/ServiceDefaults/"]
COPY ["src/SharedUtils/SharedUtils.csproj", "src/SharedUtils/"]
RUN dotnet restore "./src/GitcgNetCord.InternalApi/GitcgNetCord.InternalApi.csproj"
COPY . .
WORKDIR "/src/src/GitcgNetCord.InternalApi"
RUN dotnet build "./GitcgNetCord.InternalApi.csproj" -c $BUILD_CONFIGURATION --no-restore -o /app/build ${APP_VERSION:+-p:InformationalVersion="$APP_VERSION"}

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
ARG APP_VERSION
RUN dotnet publish "./GitcgNetCord.InternalApi.csproj" -c $BUILD_CONFIGURATION --no-restore -o /app/publish /p:UseAppHost=false ${APP_VERSION:+-p:InformationalVersion="$APP_VERSION"}

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
HEALTHCHECK --interval=30s --timeout=5s --start-period=45s --retries=3 \
    CMD curl -fsS http://127.0.0.1:8080/health >/dev/null || exit 1
ENTRYPOINT ["dotnet", "GitcgNetCord.InternalApi.dll"]
