#!/usr/bin/env bash
# Sends the deploy inputs to the server, where server/deploy.sh starts the images publish.sh pushed.
# Inputs: IMAGE_TAG (as for publish.sh), REGISTRY_USER and REGISTRY_TOKEN (pull access), DEPLOY_HOST, DEPLOY_SSH_KEY (private key of the deploy user) and DEPLOY_KNOWN_HOSTS (the server's host key line).
# Optional: OVERWRITE_PRESETS=true replaces the preset files on the server with the ones in the repository; otherwise only missing ones are added.
set -euo pipefail
cd "$(dirname "$0")"

ssh_dir=$(mktemp -d)
trap 'rm -rf "$ssh_dir"' EXIT
printf '%s\n' "$DEPLOY_SSH_KEY" > "$ssh_dir/key"
chmod 600 "$ssh_dir/key"
printf '%s\n' "$DEPLOY_KNOWN_HOSTS" > "$ssh_dir/known_hosts"
ssh_options=(-i "$ssh_dir/key" -o IdentitiesOnly=yes -o BatchMode=yes -o "UserKnownHostsFile=$ssh_dir/known_hosts")

bundle_checksum=$(export LC_ALL=C; cat compose.yaml Caddyfile presets/*.json server/* | sha256sum)

# sent over stdin, so the token never shows up in a command line
printf '%s\n' "$IMAGE_TAG" "$REGISTRY_USER" "$REGISTRY_TOKEN" "${OVERWRITE_PRESETS:-false}" "${bundle_checksum%% *}" |
  ssh "${ssh_options[@]}" "deploy@$DEPLOY_HOST" sudo -n /opt/budget-manager/server/deploy.sh
