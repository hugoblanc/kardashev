# Serveur de parties en ligne de Kardashev (docs/serveur-en-ligne.md).
# Contexte de build : la racine du dépôt (Coolify : build pack Dockerfile, base directory /, Dockerfile /src/Server/Dockerfile).
#   docker build -f src/Server/Dockerfile -t kardashev-server .
#   docker run --rm -p 8080:8080 kardashev-server

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# Restore first, from the project files only: the layer is reused while no dependency changes.
COPY src/Sim/Sim.csproj src/Sim/Version.props src/Sim/
COPY src/Bots/Bots.csproj src/Bots/
COPY src/Net/Net.csproj src/Net/
COPY src/Server/Server.csproj src/Server/
RUN dotnet restore src/Server/Server.csproj
COPY src/Sim/ src/Sim/
COPY src/Bots/ src/Bots/
COPY src/Net/ src/Net/
COPY src/Server/ src/Server/
RUN dotnet publish src/Server/Server.csproj -c Release -o /app --no-restore

# Chiseled: no shell, no package manager, runs as the non-root user "app" (uid 1654).
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled
WORKDIR /app
COPY --from=build /app .
# The website served at / (SiteFiles.Find looks for site/ beside the binary). The game's binary is not in the image.
COPY site/ site/
ENV ASPNETCORE_HTTP_PORTS=8080 \
    Relay__TrustedProxies=10.0.0.0/8 \
    DOTNET_gcServer=0
EXPOSE 8080
USER app
HEALTHCHECK --interval=30s --timeout=5s --start-period=10s --retries=3 CMD ["dotnet", "Kardashev.Server.dll", "--healthcheck"]
ENTRYPOINT ["dotnet", "Kardashev.Server.dll"]
