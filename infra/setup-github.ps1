# Gives GitHub Actions access to a server prepared by cloud-init.yaml, through the secrets deploy.yml reads. The only GitHub-specific setup step; safe to run again.
param(
    [Parameter(Mandatory)][string]$HostAddress,
    # private key of the deploy user
    [Parameter(Mandatory)][string]$SshKey,
    # known_hosts file holding the server's host key
    [Parameter(Mandatory)][string]$KnownHosts
)

$ErrorActionPreference = 'Stop'
$SshKey = (Resolve-Path $SshKey).Path
$KnownHosts = (Resolve-Path $KnownHosts).Path
# gh finds the repository from the working directory
Set-Location $PSScriptRoot

function Assert-Success([string]$step) {
    if ($LASTEXITCODE -ne 0) { throw "$step failed (exit code $LASTEXITCODE)" }
}

if (-not (Get-Command gh -ErrorAction SilentlyContinue)) {
    winget install --exact --id GitHub.cli --accept-package-agreements --accept-source-agreements
    $env:Path = [Environment]::GetEnvironmentVariable('Path', 'Machine') + ';' + [Environment]::GetEnvironmentVariable('Path', 'User')
    if (-not (Get-Command gh -ErrorAction SilentlyContinue)) { throw 'gh is not available, open a new terminal and run the script again' }
}

gh auth status
if ($LASTEXITCODE -ne 0) {
    gh auth login
    Assert-Success 'gh auth login'
}

gh secret set DEPLOY_HOST --body $HostAddress
Assert-Success 'gh secret set DEPLOY_HOST'
# cmd redirects the files byte for byte; a PowerShell pipe would rewrite the line endings
cmd /c "gh secret set DEPLOY_SSH_KEY < ""$SshKey"""
Assert-Success 'gh secret set DEPLOY_SSH_KEY'
cmd /c "gh secret set DEPLOY_KNOWN_HOSTS < ""$KnownHosts"""
Assert-Success 'gh secret set DEPLOY_KNOWN_HOSTS'
