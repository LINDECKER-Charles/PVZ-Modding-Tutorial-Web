# syntax=docker/dockerfile:1.7
# API ASP.NET Core. Contexte de build : racine du dépôt (cf. .dockerignore).
# Image sans configuration ni secret : tout arrive par l'environnement du conteneur.

FROM mcr.microsoft.com/dotnet/sdk:10.0-noble AS build
WORKDIR /src

# Restauration seule d'abord : couche réutilisée tant que le csproj ne bouge pas.
COPY back-pvzf-modding/back-boiler-auth.csproj back-pvzf-modding/
RUN dotnet restore back-pvzf-modding/back-boiler-auth.csproj -r linux-x64

COPY back-pvzf-modding/ back-pvzf-modding/
RUN dotnet publish back-pvzf-modding/back-boiler-auth.csproj \
      -c Release -r linux-x64 --self-contained false --no-restore \
      -p:UseAppHost=false -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble AS runtime

# SECURITY_REFRESH (semaine ISO, posée par la CI) invalide le cache de la couche de mise à jour :
# sans lui, buildx resservirait des paquets figés et la porte trivy rougirait sans remède.
ARG SECURITY_REFRESH=local
# Correctifs de sécurité de la distribution (l'image de base est publiée avant eux ; porte
# trivy de la CI). curl : sonde HEALTHCHECK. pg_dump 18 (dépôt PGDG : même majeure que le
# serveur, absente des dépôts Ubuntu) et age : instantanés chiffrés de l'onglet Sauvegardes.
RUN apt-get update \
 && apt-get upgrade -y --no-install-recommends \
 && apt-get install -y --no-install-recommends ca-certificates curl age \
 && install -d /usr/share/postgresql-common/pgdg \
 && curl -fsSL -o /usr/share/postgresql-common/pgdg/apt.postgresql.org.asc \
      https://www.postgresql.org/media/keys/ACCC4CF8.asc \
 && . /etc/os-release \
 && echo "deb [signed-by=/usr/share/postgresql-common/pgdg/apt.postgresql.org.asc] https://apt.postgresql.org/pub/repos/apt ${VERSION_CODENAME}-pgdg main" \
      > /etc/apt/sources.list.d/pgdg.list \
 && apt-get update \
 && apt-get install -y --no-install-recommends postgresql-client-18 \
 && pg_dump --version | grep -q ' 18\.' \
 && rm -rf /var/lib/apt/lists/*

WORKDIR /app
COPY --from=build /app/publish ./

# Seuls chemins écrits à l'exécution (médias uploadés, journaux système et d'audit),
# montés en volumes nommés : ils héritent de ce propriétaire à leur création.
RUN mkdir -p wwwroot/uploads logs \
 && chown -R "$APP_UID:$APP_UID" wwwroot/uploads logs

ARG APP_REVISION=unknown
LABEL org.opencontainers.image.revision="$APP_REVISION"
ENV APP_REVISION="$APP_REVISION" \
    ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_RUNNING_IN_CONTAINER=true

EXPOSE 8080
USER $APP_UID

HEALTHCHECK --interval=30s --timeout=5s --start-period=30s --retries=3 \
  CMD curl --fail --silent --show-error --output /dev/null http://127.0.0.1:8080/health/live

STOPSIGNAL SIGTERM
ENTRYPOINT ["dotnet", "back-boiler-auth.dll"]
