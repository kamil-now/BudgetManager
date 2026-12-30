#!/usr/bin/env bash
# Turns off root and password login over SSH. Run by the admin user with sudo over a new connection, which proves the login and the sudo password before root is locked out.
# A failure leaves sshd as it was.
set -euo pipefail

admin=${SUDO_USER:-root}
[[ $EUID -eq 0 && $admin != root ]] || { echo "run it with sudo as the admin user, not as root" >&2; exit 2; }

target=/etc/ssh/sshd_config.d/00-budget-manager.conf
previous=$(mktemp)
trap 'rm -f "$previous"' EXIT
if [[ -f $target ]]; then cp "$target" "$previous"; fi

# called in a condition, where set -e has no effect
apply() {
  { cat "$(dirname "$0")/sshd.conf" && echo "AllowUsers $admin deploy"; } > "$target" || return 1
  local hidden effective expected
  # settings sshd -T does not show: Match blocks, also in included files, and options on the command line of the service
  hidden=$(grep -RiE '^[[:space:]]*"?(match|include)\b|^SSHD_OPTS=.' /etc/ssh/sshd_config /etc/ssh/sshd_config.d /etc/default/ssh | grep -vE ':Include /etc/ssh/sshd_config\.d/\*\.conf$')
  if [[ -n $hidden ]]; then printf 'these lines can bypass the settings, remove them:\n%s\n' "$hidden" >&2; return 1; fi
  effective=$(sshd -T | grep -E '^(permitrootlogin|passwordauthentication|kbdinteractiveauthentication|allowusers) ' | sort) || return 1
  expected=$(printf '%s\n' 'permitrootlogin no' 'passwordauthentication no' 'kbdinteractiveauthentication no' "allowusers $admin" 'allowusers deploy' | sort)
  if [[ $effective != "$expected" ]]; then printf 'another file changes the sshd settings, which are now:\n%s\n' "$effective" >&2; return 1; fi
  systemctl reload ssh
}

if ! apply; then
  if [[ -s $previous ]]; then cp "$previous" "$target"; else rm -f "$target"; fi
  echo "failed, sshd keeps its previous configuration" >&2
  exit 1
fi
echo "root and password login are off, only $admin and deploy may log in"
