# Build context: repository root (see Server/docker-compose.yml).
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY Server/ProgressApi/ProgressApi.csproj Server/ProgressApi/
RUN dotnet restore Server/ProgressApi/ProgressApi.csproj
COPY Server/ProgressApi/ Server/ProgressApi/
RUN dotnet publish Server/ProgressApi/ProgressApi.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:8080 \
    KI_DATA_DIR=/data \
    DOTNET_CLI_TELEMETRY_OPTOUT=1
# SQLite database lives in a volume so it survives container rebuilds.
RUN mkdir -p /data && chown app:app /data
USER app
VOLUME /data
EXPOSE 8080
HEALTHCHECK --interval=15s --timeout=5s --start-period=15s --retries=3 CMD ["dotnet", "ProgressApi.dll", "healthcheck"]
ENTRYPOINT ["dotnet", "ProgressApi.dll"]
