# Creates the Hetzner server, then runs ../setup-github.ps1 to give GitHub access to it. Safe to run again: existing keys, settings and the server are kept.
param([string]$Domain = '')

$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

function Assert-Success([string]$step) {
    if ($LASTEXITCODE -ne 0) { throw "$step failed (exit code $LASTEXITCODE)" }
}

function Install-Tool([string]$command, [string]$package) {
    if (Get-Command $command -ErrorAction SilentlyContinue) { return }
    winget install --exact --id $package --accept-package-agreements --accept-source-agreements
    $env:Path = [Environment]::GetEnvironmentVariable('Path', 'Machine') + ';' + [Environment]::GetEnvironmentVariable('Path', 'User')
    if (-not (Get-Command $command -ErrorAction SilentlyContinue)) { throw "$command is not available, open a new terminal and run the script again" }
}

# cmd runs ssh-keygen, because Windows PowerShell drops an empty -N argument
function New-SshKey([string]$path, [string]$comment) {
    if (Test-Path $path) { return }
    New-Item -ItemType Directory -Force (Split-Path $path) | Out-Null
    cmd /c "ssh-keygen -q -t ed25519 -f ""$path"" -C $comment -N """""
    Assert-Success 'ssh-keygen'
}

# key type and key, without the comment
function Get-PublicKey([string]$path) {
    ((Get-Content "$path.pub") -split ' ')[0..1] -join ' '
}

Install-Tool 'terraform' 'Hashicorp.Terraform'

$adminKey = Join-Path $HOME '.ssh\id_ed25519'
$deployKey = Join-Path $PSScriptRoot 'budget-manager-deploy'
New-SshKey $adminKey 'budget-manager-admin'
New-SshKey $deployKey 'budget-manager-deploy'

if (-not (Test-Path 'terraform.tfvars')) {
    $token = [Net.NetworkCredential]::new('', (Read-Host 'Hetzner API token' -AsSecureString)).Password
    @(
        "hcloud_token          = ""$token"""
        "admin_ssh_public_key  = ""$(Get-PublicKey $adminKey)"""
        "deploy_ssh_public_key = ""$(Get-PublicKey $deployKey)"""
        "domain                = ""$Domain"""
    ) | Set-Content 'terraform.tfvars' -Encoding ascii
}

terraform init
Assert-Success 'terraform init'
# asks for confirmation; billing starts here
terraform apply
if ($LASTEXITCODE -ne 0) {
    throw 'terraform apply failed. If the server type is out of stock, add location = "hel1" (or "fsn1") to terraform.tfvars and run the script again. If the token is wrong, fix it there.'
}
$ip = terraform output -raw ipv4_address
Assert-Success 'terraform output'

# the first connection records the host key for the workflow; .terraform is gitignored
$knownHosts = '.terraform/known_hosts'
if (Test-Path $knownHosts) { Remove-Item $knownHosts }
$ssh = @('-i', $deployKey, '-o', 'IdentitiesOnly=yes', '-o', 'BatchMode=yes', '-o', 'ConnectTimeout=10', '-o', 'StrictHostKeyChecking=accept-new',
    '-o', 'HostKeyAlgorithms=ssh-ed25519', '-o', "UserKnownHostsFile=$knownHosts", "deploy@$ip")

Write-Host 'Waiting for the first boot to finish, this takes a few minutes'
$ready = $false
for ($i = 0; $i -lt 60 -and -not $ready; $i++) {
    ssh @ssh 'cloud-init status --wait'
    # a second connection, so it has the docker group cloud-init adds to the deploy user
    ssh @ssh 'docker ps -q && test -s /opt/budget-manager/.env'
    $ready = $LASTEXITCODE -eq 0
    if (-not $ready) { Start-Sleep -Seconds 10 }
}
if (-not $ready) { throw "the server is not ready, see /var/log/cloud-init-output.log on $ip" }

# another CI needs its own replacement for this step
& (Join-Path $PSScriptRoot '..\setup-github.ps1') -HostAddress $ip -SshKey $deployKey -KnownHosts $knownHosts

$siteDomain = ssh @ssh 'grep ^DOMAIN= /opt/budget-manager/.env | cut -d= -f2'
Assert-Success 'reading the domain'

Write-Host ''
Write-Host "Server ready: $ip"
if (-not $siteDomain.EndsWith('.sslip.io')) { Write-Host "Create a DNS A record: $siteDomain -> $ip (no AAAA record)" }
Write-Host "Push to main to deploy. The site will be at https://$siteDomain"
Write-Host 'Back up terraform.tfvars, terraform.tfstate and budget-manager-deploy, they are not in git.'
