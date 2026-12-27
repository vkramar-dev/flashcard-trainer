# The build context is the solution folder.
# The SDK version is the same as in global.json.
FROM mcr.microsoft.com/dotnet/sdk:11.0.101 AS build
WORKDIR /src

COPY . .
# The cache keeps the downloaded packages between builds.
RUN --mount=type=cache,target=/root/.nuget/packages \
    dotnet publish KramarDev.FlashcardTrainer.WebApi \
    --configuration Release --output /app/publish \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

COPY --from=build /app/publish/ ./
USER $APP_UID
ENTRYPOINT ["dotnet", "KramarDev.FlashcardTrainer.WebApi.dll"]
