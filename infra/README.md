# Deployment

The server runs `compose.yaml`: Caddy (HTTPS), API, UI and postgres.

## First deploy

1. Create the server: [hetzner/README.md](hetzner/README.md), or [Another provider](#another-provider).
2. Push to `main`.
3. Wait for the `Deploy` workflow on GitHub to finish.
4. Allow your email to register (below).
5. Open `https://<domain>`. The setup script printed the address.

## Deploy

Every push to `main` deploys once `Run Tests` passes. To deploy without a push: GitHub > Actions > Deploy > Run workflow.

## Allow an email to register

Nobody can register until their email is on the list. Run from the repository root:

```powershell
ssh -i infra/hetzner/budget-manager-deploy deploy@<ip> "echo you@example.com >> /opt/budget-manager/config/allowed-emails.txt"
```

It takes effect immediately. Removing an email from `allowed-emails.txt` does not delete the account. The email is not verified, so whoever registers a listed address first gets it.

## Backups

Every deploy saves a database dump to `/opt/budget-manager/backups` on the server first and keeps the last 10. To copy them:

```powershell
scp -i infra/hetzner/budget-manager-deploy "deploy@<ip>:/opt/budget-manager/backups/*" .
```

## Change the domain

1. Point the new domain's A record at the server.
2. Set it on the server:
   ```powershell
   ssh -i infra/hetzner/budget-manager-deploy deploy@<ip> "sed -i 's/^DOMAIN=.*/DOMAIN=new.example.com/' /opt/budget-manager/.env"
   ```
3. Run the `Deploy` workflow.

## Secrets

The database password and JWT secret are generated on the server at first boot, in `/opt/budget-manager/.env`. They are not in git, Terraform or GitHub.

## Another provider

1. Create an Ubuntu 24.04 VM. Use `cloud-init.yaml` as its user data, with `${deploy_ssh_public_key}` replaced by the deploy public key and `${domain}` by your domain (or `<ip with dashes>.sslip.io`, e.g. `1-2-3-4.sslip.io`).
2. Open TCP 22, 80, 443 and UDP 443.
3. Turn IPv6 off. Over IPv6 the API sees docker's address instead of the client's, which breaks its login rate limit.
4. Save the server's host key: `ssh-keyscan -t ed25519 <ip> > known_hosts`
5. Run `.\infra\setup-github.ps1 -HostAddress <ip> -SshKey <deploy private key file> -KnownHosts known_hosts`

## Another CI

1. Disable `.github/workflows/deploy.yml`.
2. After the tests pass, run `infra/publish.sh`, then `infra/deploy.sh`. The environment variables each needs are listed at the top of the script.
3. `REGISTRY_TOKEN` must be a registry token. `GITHUB_TOKEN` only exists in GitHub Actions.
