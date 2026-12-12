# syntax=docker/dockerfile:1.7
# Front Angular SSR (Express). Contexte de build : racine du dépôt (cf. .dockerignore).
# Build `docker` : aucune origine figée, l'image est promue telle quelle staging -> prod ;
# PVZF_SITE_URL et PVZF_API_ORIGIN sont exigées au démarrage (cf. src/server.ts).

FROM node:24-bookworm-slim AS build
WORKDIR /src

COPY front-pvzf-modding/package.json front-pvzf-modding/package-lock.json ./
RUN npm ci --no-audit --no-fund

COPY front-pvzf-modding/ ./
RUN npm run build:docker \
 && test -f dist/pvzf-modding/server/server.mjs \
 && test -d dist/pvzf-modding/browser

FROM node:24-bookworm-slim AS runtime

# SECURITY_REFRESH (semaine ISO, posée par la CI) invalide le cache de la couche de mise à jour :
# sans lui, buildx resservirait des paquets figés et la porte trivy rougirait sans remède.
ARG SECURITY_REFRESH=local
# Correctifs de sécurité de la distribution (porte trivy de la CI). Le bundle serveur
# embarque ses dépendances : npm/corepack n'ont rien à faire ici.
RUN apt-get update \
 && apt-get upgrade -y --no-install-recommends \
 && rm -rf /var/lib/apt/lists/* \
           /usr/local/lib/node_modules/npm /usr/local/lib/node_modules/corepack \
           /usr/local/bin/npm /usr/local/bin/npx /usr/local/bin/corepack

WORKDIR /app
# Fichiers de l'application possédés par root, en lecture seule pour l'utilisateur node.
COPY --from=build /src/dist/pvzf-modding ./

ARG APP_REVISION=unknown
LABEL org.opencontainers.image.revision="$APP_REVISION"
ENV APP_REVISION="$APP_REVISION" \
    NODE_ENV=production \
    PORT=4000

EXPOSE 4000
USER node

HEALTHCHECK --interval=30s --timeout=5s --start-period=20s --retries=3 \
  CMD ["node", "-e", "fetch('http://127.0.0.1:4000/healthz').then(r=>process.exit(r.ok?0:1),()=>process.exit(1))"]

CMD ["node", "server/server.mjs"]
