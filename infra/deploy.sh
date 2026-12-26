#!/usr/bin/env bash
# Copies the stack definition to the server and starts the images publish.sh pushed.
# Inputs: IMAGE_PREFIX and IMAGE_TAG (as for publish.sh), REGISTRY_USER and REGISTRY_TOKEN (pull access),
# DEPLOY_HOST, DEPLOY_SSH_KEY (private key of the deploy user) and DEPLOY_KNOWN_HOSTS (the server's host key line).
# Optional: OVERWRITE_PRESETS=true replaces the preset files on the server with the ones in the repository; otherwise only missing ones are added.
set -euo pipefail
cd "$(dirname "$0")"
registry=${IMAGE_PREFIX%%/*}

ssh_dir=$(mktemp -d)
trap 'rm -rf "$ssh_dir"' EXIT
printf '%s\n' "$DEPLOY_SSH_KEY" > "$ssh_dir/key"
chmod 600 "$ssh_dir/key"
printf '%s\n' "$DEPLOY_KNOWN_HOSTS" > "$ssh_dir/known_hosts"
ssh_options=(-i "$ssh_dir/key" -o IdentitiesOnly=yes -o BatchMode=yes -o "UserKnownHostsFile=$ssh_dir/known_hosts")

scp -r "${ssh_options[@]}" compose.yaml Caddyfile presets "deploy@$DEPLOY_HOST:/opt/budget-manager/"
# the script is expanded here and sent over stdin, so the token never shows up in a command line
ssh "${ssh_options[@]}" "deploy@$DEPLOY_HOST" bash -s <<EOF
set -eo pipefail
umask 077
cd /opt/budget-manager
sed -i '/^IMAGE_/d' .env
printf 'IMAGE_PREFIX=%s\nIMAGE_TAG=%s\n' '$IMAGE_PREFIX' '$IMAGE_TAG' >> .env
echo '$REGISTRY_TOKEN' | docker login '$registry' -u '$REGISTRY_USER' --password-stdin
docker compose pull
# the API migrates on startup, so dump the database first and keep the newest 10; the first deploy has nothing to dump
if [ -n "\$(docker compose ps -aq budget-manager-db)" ]; then
  mkdir -p backups
  docker compose exec -T budget-manager-db sh -c 'pg_dump -U "\$POSTGRES_USER" -d "\$POSTGRES_DB"' < /dev/null | gzip > backups/dump.part
  mv backups/dump.part "backups/\$(date -u +%Y%m%dT%H%M%SZ).sql.gz"
  ls backups/*.sql.gz | head -n -10 | xargs -r rm --
fi
# docker would create the missing folder as root, and allowed-emails.txt is edited by the deploy user
mkdir -p config/presets
# existing files stay, because they are edited by hand on the server
if [ '${OVERWRITE_PRESETS:-false}' = true ]; then cp presets/*.json config/presets/
else cp --update=none presets/*.json config/presets/; fi
docker compose up -d --remove-orphans
# up does not notice a changed Caddyfile, because only the mounted file's contents differ
docker compose restart budget-manager-proxy
docker logout '$registry'
# every deploy has its own tag, so old images are unused but never dangling
docker image prune -af
EOF
