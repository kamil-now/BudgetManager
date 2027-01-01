#!/usr/bin/env bash
# Starts the images publish.sh pushed. Runs as root through sudo for the deploy user, whose key can do nothing else.
# The input comes over stdin, one value per line; the checksum covers the server files of the deployed commit, see infra/deploy.sh.
set -euo pipefail
umask 027
cd /opt/budget-manager

IFS= read -r image_tag
IFS= read -r registry_user
IFS= read -r registry_token
IFS= read -r overwrite_presets
IFS= read -r bundle_checksum
exec < /dev/null

[[ $image_tag =~ ^[A-Za-z0-9_][A-Za-z0-9_.-]{0,127}$ ]] || { echo "invalid image tag" >&2; exit 2; }
[[ $registry_user =~ ^[A-Za-z0-9][][A-Za-z0-9._-]*$ ]] || { echo "invalid registry user" >&2; exit 2; }
[[ -n $registry_token ]] || { echo "empty registry token" >&2; exit 2; }
[[ $overwrite_presets == true || $overwrite_presets == false ]] || { echo "invalid overwrite presets" >&2; exit 2; }
[[ $bundle_checksum =~ ^[0-9a-f]{64}$ ]] || { echo "invalid checksum" >&2; exit 2; }

if [[ ! -f bundle.sha256 || $(< bundle.sha256) != "$bundle_checksum" ]]; then
  echo "server files differ from the commit, run infra/install.ps1" >&2
  exit 3
fi

image_prefix=$(sed -n 's/^IMAGE_PREFIX=//p' .env)
[[ -n $image_prefix ]] || { echo "IMAGE_PREFIX missing in .env" >&2; exit 4; }
registry=${image_prefix%%/*}

exec 9< .
flock -n 9 || { echo "another deploy is running" >&2; exit 5; }

# dumps and images share the disk with the database, which stops when it is full
(( $(df --output=avail -B1M . | tail -n 1) >= 2048 )) || { echo "less than 2 GB free on the disk" >&2; exit 6; }

trap 'docker logout "$registry" > /dev/null' EXIT
printf '%s\n' "$registry_token" | docker login "$registry" -u "$registry_user" --password-stdin

# compose would also read a compose.override.yaml
export COMPOSE_FILE=compose.yaml IMAGE_TAG=$image_tag
# GHCR sometimes does not find an image pushed seconds ago
pull() {
  for delay in 5 15 30; do
    docker compose pull && return
    sleep "$delay"
  done
  docker compose pull
}
pull

# the API migrates on startup, so dump the database first; the first deploy has nothing to dump
database=$(docker compose ps -aq budget-manager-db)
if [[ -n $database ]]; then
  docker compose exec -T budget-manager-db sh -c 'pg_dump -U "$POSTGRES_USER" -d "$POSTGRES_DB"' | gzip > backups/dump.part
  dump=$(date -u +%Y%m%dT%H%M%SZ).sql.gz
  mv backups/dump.part "backups/$dump"
  ln -sf "$dump" backups/latest.sql.gz
  # the newest 10 are counted among the old ones, so a stolen deploy key cannot push those out with repeated deploys
  find backups -name '*.sql.gz' -mtime +30 | sort | head -n -10 | xargs -r rm --
fi

# existing files stay, because they are edited by hand on the server
if [[ $overwrite_presets == true ]]; then copy_mode=(--remove-destination --backup=numbered); else copy_mode=(--update=none); fi
# copied as the admin, who can write to config: root would follow a link planted there to a file outside it
runuser -u "$(stat -c %G config)" -- cp "${copy_mode[@]}" presets/*.json config/presets/

# written only after the pull and the dump, because the boot service starts this tag and the API then migrates
sed -i '/^IMAGE_TAG=/d' .env
printf 'IMAGE_TAG=%s\n' "$image_tag" >> .env
docker compose up -d --remove-orphans
# up does not notice a changed Caddyfile, because only the mounted file's contents differ
docker compose restart budget-manager-proxy
# every deploy has its own tag, so old images are unused but never dangling
docker image prune -af
