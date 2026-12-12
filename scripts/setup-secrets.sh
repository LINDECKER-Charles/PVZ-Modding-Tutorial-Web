#!/usr/bin/env bash
# Pose tous les secrets GitHub Actions du pipeline pvzf-modding via `gh`.
# Idempotent (gh secret set écrase). Les valeurs sont lues depuis des fichiers et
# passées à `gh` sur stdin, jamais affichées. Référence : docs/DEVOPS-SECRETS.md.
#
# Source de vérité : le coffre. Avant de lancer :
#   coffre deployer PVZ-Modding-Tutorial-Web     # dépose .env.staging / .env.prod
#   gh auth login                                 # scope repo
# Puis :  bash scripts/setup-secrets.sh
set -euo pipefail

# ──────────────────────────────── CONFIG ────────────────────────────────
DEPLOY_TARGETS="${DEPLOY_TARGETS:-staging prod}"
REPO="${REPO:-}"   # owner/name ; vide = déduit du remote git

STAGING_HOST="${STAGING_HOST:-}"
STAGING_PATH="${STAGING_PATH:-/opt/pvzf-modding-staging}"
STAGING_SSH_USER="${STAGING_SSH_USER:-}"                  # vide = root
STAGING_SSH_KEY_FILE="${STAGING_SSH_KEY_FILE:-$HOME/.ssh/pvzf-modding-deploy}"

PROD_HOST="${PROD_HOST:-}"
PROD_PATH="${PROD_PATH:-/opt/pvzf-modding-prod}"
PROD_SSH_USER="${PROD_SSH_USER:-}"
PROD_SSH_KEY_FILE="${PROD_SSH_KEY_FILE:-$HOME/.ssh/pvzf-modding-deploy}"
# ─────────────────────────────────────────────────────────────────────────

cd "$(git rev-parse --show-toplevel)"
GH=(gh secret set)
[ -n "$REPO" ] && GH+=(--repo "$REPO")

command -v gh >/dev/null || { echo "gh introuvable (https://cli.github.com)" >&2; exit 1; }
gh auth status >/dev/null 2>&1 || { echo "Lancer d'abord : gh auth login" >&2; exit 1; }

set_from_file() {   # NOM FICHIER : contenu entier du fichier
  local name="$1" file="$2"
  [ -f "$file" ] || { echo "ignoré  $name : $file absent" >&2; return 0; }
  "${GH[@]}" "$name" < "$file" >/dev/null && echo "posé    $name  <- $file"
}
set_value() {       # NOM VALEUR : ignoré si vide
  local name="$1" value="$2"
  [ -n "$value" ] || { echo "ignoré  $name (vide)"; return 0; }
  printf '%s' "$value" | "${GH[@]}" "$name" >/dev/null && echo "posé    $name"
}

for env in $DEPLOY_TARGETS; do
  up=$(printf '%s' "$env" | tr '[:lower:]' '[:upper:]')
  host_var="${up}_HOST"; path_var="${up}_PATH"; user_var="${up}_SSH_USER"; key_var="${up}_SSH_KEY_FILE"
  host="${!host_var}"; path="${!path_var}"; user="${!user_var}"; keyfile="${!key_var}"
  [ -n "$host" ] || { echo "${up}_HOST requis (variable d'environnement)" >&2; exit 1; }

  set_from_file "ENV_${up}"     ".env.${env}"
  set_from_file "${up}_SSH_KEY" "$keyfile"
  set_value     "${up}_HOST"     "$host"
  set_value     "${up}_PATH"     "$path"
  set_value     "${up}_SSH_USER" "$user"

  # Empreinte de l'hôte figée maintenant : le pipeline n'a plus à faire confiance au
  # premier contact (ssh-keyscan au moment du déploiement).
  known=$(ssh-keyscan -H "$host" 2>/dev/null || true)
  set_value "${up}_SSH_KNOWN_HOSTS" "$known"
done

echo "Terminé. Vérifier : gh secret list${REPO:+ --repo $REPO}"
