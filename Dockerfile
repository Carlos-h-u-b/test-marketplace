# syntax=docker/dockerfile:1

# ---- build ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restaura usando os lock files em modo travado: pacote alterado sem revisão = build falha.
COPY .editorconfig global.json nuget.config Directory.Build.props Directory.Packages.props Velas.slnx ./
COPY src/ src/
RUN dotnet restore src/Velas.Web/Velas.Web.csproj --locked-mode

RUN dotnet publish src/Velas.Web/Velas.Web.csproj -c Release -o /app --no-restore /p:UseAppHost=false

# ---- runtime ----
# Imagem "chiseled": sem shell, sem gerenciador de pacotes, roda como usuário não-root (app, UID 1654).
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled AS runtime
WORKDIR /app
COPY --from=build /app .

ENV ASPNETCORE_HTTP_PORTS=8080 \
    ASPNETCORE_HTTPS_PORT=443 \
    DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_GCHeapHardLimitPercent=0x4B
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Velas.Web.dll"]
