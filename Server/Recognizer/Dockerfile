# Build context: repository root (see Server/docker-compose.yml).
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY Server/Shared/ Server/Shared/
COPY Server/Recognizer/ Server/Recognizer/
RUN dotnet publish Server/Recognizer/Recognizer.csproj -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app .
# Trained weights + class names + threshold produced by ML/Trainer.
COPY ML/model/sketch_cnn.bin ML/model/model.json /app/model/
ENV ASPNETCORE_URLS=http://+:8081 \
    KI_MODEL_DIR=/app/model \
    DOTNET_CLI_TELEMETRY_OPTOUT=1
USER app
EXPOSE 8081
HEALTHCHECK --interval=15s --timeout=5s --start-period=10s --retries=3 CMD ["dotnet", "Recognizer.dll", "healthcheck"]
ENTRYPOINT ["dotnet", "Recognizer.dll"]
