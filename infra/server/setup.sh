#!/usr/bin/env bash
# Prepares the server for the restricted deploy: admin user, root-owned stack folder, deploy key limited to server/deploy.sh, automatic updates and the boot service.
# Run as root from the copied bundle (files of infra/ plus admin.pub): setup.sh <admin user> <image prefix>. Safe to run again, never restarts containers.
set -euo pipefail
umask 022

die() { echo "$1" >&2; exit 1; }

admin=${1:-}
image_prefix=${2:-}
stack=/opt/budget-manager
deploy_command='restrict,command="sudo -n /opt/budget-manager/server/deploy.sh"'
deploy_keys=~deploy/.ssh/authorized_keys

[[ $EUID -eq 0 ]] || die "run it as root"
[[ $admin =~ ^[a-z][a-z0-9-]{0,31}$ && $admin != root && $admin != deploy ]] || die "invalid admin user"
[[ $image_prefix =~ ^[a-z0-9][a-z0-9._:-]*(/[a-z0-9._-]+)+$ ]] || die "invalid image prefix"
[[ -f $stack/.env ]] || die "$stack/.env is missing, cloud-init.yaml creates it with the server"
[[ -f $deploy_keys ]] || die "the deploy user has no authorized_keys"
# the group is the admin's once setup.sh has finished with the folder
shared_with=$(stat -c %G "$stack/config" 2> /dev/null || echo root)
[[ $shared_with == root || $shared_with == deploy || $shared_with == "$admin" ]] || die "the server is already set up for the admin user $shared_with"

exec 9< "$stack"
flock -n 9 || die "a deploy is running"

# the Windows checkout has CRLF, which breaks the scripts and the checksum
bundle=$(cd "$(dirname "$0")/.." && pwd)
sed -i 's/\r$//' "$bundle"/{compose.yaml,Caddyfile,admin.pub,presets/*.json,server/*}
admin_key=$(cut -d' ' -f1,2 "$bundle/admin.pub")
[[ $admin_key =~ ^(ssh|ecdsa)-[a-z0-9-]+\ AAAA[A-Za-z0-9+/=]+$ ]] || die "admin.pub is not a public key"
visudo -cf "$bundle/server/sudoers"

# before the changes below, because apt fails when the mirrors are unreachable or an update runs for too long
export DEBIAN_FRONTEND=noninteractive
apt-get update
apt-get install -y -o DPkg::Lock::Timeout=300 unattended-upgrades

id "$admin" > /dev/null 2>&1 || useradd --create-home --shell /bin/bash --groups sudo "$admin"
[[ $(sudo -l -U "$admin") != *NOPASSWD* ]] || die "$admin can use sudo without a password"
[[ ! " $(id -nG "$admin") " =~ \ (docker|lxd)\  ]] || die "$admin is in the docker or lxd group, which equals root without a password"
[[ $(passwd -S "$admin" | cut -d' ' -f2) == P ]] || passwd "$admin"
# as the admin, because root would follow a link planted in the home folder
runuser "$admin" -c 'umask 077; mkdir -p ~/.ssh; read -r key; grep -qs "^$key" ~/.ssh/authorized_keys || printf "\n%s\n" "$key" >> ~/.ssh/authorized_keys' <<< "$admin_key"

chown root:root "$stack"
chmod 755 "$stack"
# written again at the end, so deploys are refused after an unfinished setup
rm -f "$stack/bundle.sha256"
rm -rf "$stack/presets" "$stack/server"
install -d "$stack/presets" "$stack/server"
install -m 644 "$bundle/compose.yaml" "$bundle/Caddyfile" "$stack/"
install -m 644 "$bundle"/presets/*.json "$stack/presets/"
install -m 644 "$bundle"/server/* "$stack/server/"
chmod 755 "$stack"/server/*.sh

# the last expression ends the file with a newline
sed -i -e '/^IMAGE_PREFIX=/d' -e '$a\' "$stack/.env"
echo "IMAGE_PREFIX=$image_prefix" >> "$stack/.env"
chown root:root "$stack/.env"
chmod 600 "$stack/.env"

# only once: afterwards new files inherit the group, and root must not walk through folders where the admin can plant links
if [[ $shared_with != "$admin" ]]; then
  mkdir -p "$stack/config/presets" "$stack/backups"
  chmod -R u=rwX,g=rwX,o= "$stack/config"
  chmod -R u=rwX,g=rX,o= "$stack/backups"
  find "$stack/config" "$stack/backups" -type d -exec chmod g+s {} +
  chown -hR "root:$admin" "$stack/backups"
  chown -hR "root:$admin" "$stack/config"
fi

install -m 440 "$stack/server/sudoers" /etc/sudoers.d/budget-manager
keys=$(grep -v '^[[:space:]]*#' "$deploy_keys" | grep -oE '(ssh|ecdsa)-[a-z0-9-]+ AAAA[A-Za-z0-9+/=]+')
# as the deploy user, because root would follow a link planted in the home folder
sed "s|^|$deploy_command |" <<< "$keys" |
  runuser deploy -c 'umask 077; cd ~ && cat > .ssh/authorized_keys.new && mv .ssh/authorized_keys.new .ssh/authorized_keys && rm -f .ssh/authorized_keys2 .docker/config.json'
usermod -G '' deploy
# a process started before keeps the docker group
pkill -KILL -u deploy || true

install -m 644 "$stack/server/apt.conf" /etc/apt/apt.conf.d/52budget-manager
install -m 644 "$stack/server/budget-manager.service" /etc/systemd/system/
systemctl daemon-reload
systemctl enable budget-manager.service

cd "$stack"
# the same files in the same order as in infra/deploy.sh
bundle_checksum=$(export LC_ALL=C; cat compose.yaml Caddyfile presets/*.json server/* | sha256sum)
echo "${bundle_checksum%% *}" > bundle.sha256
echo "server files installed for $admin"
