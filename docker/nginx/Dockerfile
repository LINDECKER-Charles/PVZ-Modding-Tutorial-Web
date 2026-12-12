# syntax=docker/dockerfile:1.7
# Porte d'entrée unique du stack : seule à rejoindre le réseau `edge` en déploiement
# (Caddy, infra-vps) et seule à publier un port en local. Route par chemin vers l'API
# et le SSR, qui restent sur le réseau privé du stack.

# Branche stable (1.29 n'est plus maintenue). Correctifs de sécurité Alpine appliqués au
# build (porte trivy de la CI), puis retour à l'utilisateur non privilégié de l'image.
FROM nginxinc/nginx-unprivileged:1.30-alpine

# SECURITY_REFRESH (semaine ISO, posée par la CI) invalide le cache de la couche de mise à jour :
# sans lui, buildx resservirait des paquets figés et la porte trivy rougirait sans remède.
ARG SECURITY_REFRESH=local
USER root
RUN apk upgrade --no-cache
USER 101

COPY docker/nginx/nginx.conf /etc/nginx/nginx.conf
COPY docker/nginx/snippets/ /etc/nginx/snippets/
COPY docker/nginx/conf.d/default.conf /etc/nginx/conf.d/default.conf

ARG APP_REVISION=unknown
LABEL org.opencontainers.image.revision="$APP_REVISION"

EXPOSE 8080

HEALTHCHECK --interval=30s --timeout=5s --start-period=10s --retries=3 \
  CMD wget -q -O /dev/null http://127.0.0.1:8080/nginx-health || exit 1
