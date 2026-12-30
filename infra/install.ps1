# Copies the server files of this folder to a server and installs them with server/setup.sh, then turns root and password login off. Safe to run again; run it after every change of the files it copies.
# The sudo password of the admin user is typed into the ssh terminal.
param(
    [Parameter(Mandatory)][string]$HostAddress,
    [Parameter(Mandatory)][string]$AdminUser,
    # root for the first run on a server that cloud-init prepared, otherwise the admin user
    [string]$LoginUser = $AdminUser,
    # private key of the admin user, its .pub file is installed for the admin user
    [string]$AdminKey = (Join-Path $HOME '.ssh\id_ed25519'),
    # as for publish.sh; empty for the GitHub registry of this repository
    [string]$ImagePrefix = ''
)

$ErrorActionPreference = 'Stop'
$AdminKey = (Resolve-Path $AdminKey).Path
# gh finds the repository from the working directory
Set-Location $PSScriptRoot

function Assert-Success([string]$step) {
    if ($LASTEXITCODE -ne 0) { throw "$step failed (exit code $LASTEXITCODE)" }
}

if (-not $ImagePrefix) {
    $repository = gh repo view --json nameWithOwner --jq .nameWithOwner
    Assert-Success 'gh repo view'
    $ImagePrefix = "ghcr.io/$repository".ToLower()
}

# without a password fallback, which would hide a key that does not work until password login is off
$sshOptions = @('-i', $AdminKey, '-o', 'IdentitiesOnly=yes', '-o', 'PreferredAuthentications=publickey')
$login = "$LoginUser@$HostAddress"

$remote = ssh @sshOptions $login 'mktemp -d'
Assert-Success 'creating the temporary folder'
if ($remote -notmatch '^/tmp/[A-Za-z0-9._-]+$') { throw "unexpected temporary folder: $remote" }

try {
    scp -r @sshOptions compose.yaml Caddyfile presets server "${login}:$remote/"
    Assert-Success 'copying the server files'
    scp @sshOptions "$AdminKey.pub" "${login}:$remote/admin.pub"
    Assert-Success 'copying the public key'
    ssh -t @sshOptions $login "sudo bash $remote/server/setup.sh $AdminUser $ImagePrefix"
    Assert-Success 'setup.sh'
}
finally {
    ssh @sshOptions $login "rm -rf $remote"
}

# a new connection as the admin user proves its key and password before root login is turned off
ssh -t @sshOptions "$AdminUser@$HostAddress" 'sudo /opt/budget-manager/server/harden-ssh.sh'
Assert-Success 'harden-ssh.sh'
