# Deployment

The server runs `compose.yaml`: Caddy (HTTPS), API, UI and postgres.

## First deploy

1. Create the server: [hetzner/README.md](hetzner/README.md), or [Another provider](#another-provider).
2. Push to `main`.
3. Wait for the `Deploy` workflow on GitHub to finish.
4. Allow your email to register (below).
5. Open `https://<domain>`. The setup script printed the address.

## Set up the server

On Hetzner `hetzner/setup.ps1` runs this script for a new server. On another provider run it yourself, from the repository root:

```powershell
.\infra\install.ps1 -HostAddress <ip> -AdminUser <admin> -LoginUser root
```

- `-AdminUser` is the name of your own user on the server. The script creates it if it is missing and asks for its new `sudo` password.
- `-LoginUser` is the user that can log in now: `root` on a new Hetzner server. Leave it out once the admin user exists and has `sudo`.
- The admin user logs in with `~/.ssh/id_ed25519`. For another key add `-AdminKey <private key file>`.

What the script does:

1. It copies `compose.yaml`, `Caddyfile`, `presets/` and `server/` to the server and runs `server/setup.sh` there, which:
   - creates the admin user with `sudo` and adds its key;
   - installs the copied files in `/opt/budget-manager` and makes `root` their owner. Without `sudo`, the admin user can edit the files in `config` and read `backups`, nothing else;
   - limits the `deploy` key, which GitHub holds, to starting `server/deploy.sh`, and takes `deploy` out of the `docker` group, because access to docker equals `root`;
   - turns on automatic security updates. If one needs a restart, the server restarts at 04:00 server time;
   - adds a service that starts the app when the server boots.
2. It logs in again as the admin user and runs `server/harden-ssh.sh`, which turns off `root` and password login. From then on only the admin user and `deploy` can log in, with a key. If this login or the check of the new SSH settings fails, the SSH settings stay as they were.

It does not restart the app or change the database.

Run the script again after every change to `compose.yaml`, `Caddyfile`, `presets/` or `server/`: commit, run it, then push. Until then a deploy stops with `server files differ from the commit` and the running app stays as it was.

## Deploy

Every push to `main` deploys once `Run Tests` passes. To deploy without a push: GitHub > Actions > Deploy > Run workflow. A deploy adds preset files that are missing on the server and never changes existing ones; tick "Overwrite the preset files on the server" to replace them with the originals of the deployed commit.

## Edit the preset files

`infra/presets/` holds files that define data of the app, one per language. The deploy copies them to `/opt/budget-manager/config/presets` on the server. The API reads them on every use, so an edit there works at once, without a deploy:

```powershell
ssh -t <admin>@<ip> "nano /opt/budget-manager/config/presets/new-budget.en.json"
```

- `new-budget.<language>.json` holds the names that prefill the new-budget wizard of a user who selected that language: a budget name, its funds, and account names.
- `demo-users.<language>.json` holds the demo users: their titles and descriptions, and per budget the accounts, funds and the history of incomes, expenses, transfers, exchanges and moves between funds. A row without `month` repeats every month of the history (`months`), `month: 0` is the current month and `-1` the previous one; a day past the end of a month is its last day, and a row dated after the start of the demo is left out. A currency is the one of the file unless an account names its own. The opening balances of the funds must add up to those of the accounts, and an account in another currency opens at 0. An account can be marked with `investmentAccount`, and a budget can have `positions` (investments): each is a row with a `month`, its title as the name, `amount`, `account`, `fund` and optionally `taxPercent`, `value` (`month`, `day`, `amount`: the last update, or the closing when `closed` is `true`) and `payouts` (rows with an `amount`). A payout is an income allocated to the fund of its position, and a `value` dated after the start of the demo is left out, which leaves the position open.
- Comments and trailing commas are allowed. A property that is unknown or missing, or a `null`, makes the file invalid.
- A file that is missing or invalid is a server fault: the request fails with 500 and the API log names the file and the place in it.
- The folder is set by `Presets__Path`.

## Allow an email to register

Nobody can register until their email is on the list:

```powershell
ssh <admin>@<ip> "echo you@example.com >> /opt/budget-manager/config/allowed-emails.txt"
```

It takes effect immediately. Removing an email from `allowed-emails.txt` does not delete the account. The email is not verified, so whoever registers a listed address first gets it.

## Demo

- `POST /api/demo` starts a demo without a sign-in. It builds every user of `demo-users.<language>.json` with their budgets and signs the visitor in as the first one; the session ends after 24 hours.
- A visitor switches between the users of their demo (`POST /api/demo/switch`); nobody sees the data of another demo.
- A demo ends when the visitor signs out, or after 24 hours: the API deletes every expired demo with its data at start and then every `Demo:CleanupIntervalMinutes` (60).
- Starting demos is limited per IP address: `Demo:PermitLimit` (10) per `Demo:WindowSeconds` (3600).
- These settings are in `src/BudgetManager.Api/appsettings.json`.

## Backups

Every deploy saves a database dump to `/opt/budget-manager/backups` on the server first. Dumps are kept for 30 days, and the newest 10 of the older ones stay too. To copy the newest one:

```powershell
scp <admin>@<ip>:/opt/budget-manager/backups/latest.sql.gz .
```

To copy all of them, replace `latest.sql.gz` with `*`.

## Change the domain

1. Point the new domain's A record at the server.
2. Set it on the server:
   ```powershell
   ssh -t <admin>@<ip> "sudo sed -i 's/^DOMAIN=.*/DOMAIN=new.example.com/' /opt/budget-manager/.env"
   ```
3. On Hetzner also set `domain` in `infra/hetzner/terraform.tfvars`, which `setup.ps1` prints the address from.
4. Run the `Deploy` workflow.

## Secrets

The database password is generated on the server at first boot, in `/opt/budget-manager/.env`. It is not in git, Terraform or GitHub. The keys that protect the antiforgery tokens are generated by the API and kept in the `data_protection_keys` volume, so a deploy does not invalidate them.

## Another provider

1. Create an Ubuntu 24.04 VM. Use `cloud-init.yaml` as its user data, with `${deploy_ssh_public_key}` replaced by the deploy public key and `${domain}` by your domain (or `<ip with dashes>.sslip.io`, e.g. `1-2-3-4.sslip.io`).
2. Open TCP 22, 80, 443 and UDP 443.
3. Turn IPv6 off. Over IPv6 the API sees docker's address instead of the client's, which breaks its login rate limit.
4. Save the server's host key: `ssh-keyscan -t ed25519 <ip> > known_hosts`
5. Run `.\infra\setup-github.ps1 -HostAddress <ip> -SshKey <deploy private key file> -KnownHosts known_hosts`
6. [Set up the server](#set-up-the-server), with the first login user of the image as `-LoginUser`. The key of `-AdminKey` must be able to log in as that user.

## Another CI

1. Disable `.github/workflows/deploy.yml`.
2. After the tests pass, run `infra/publish.sh`, then `infra/deploy.sh`. The environment variables each needs are listed at the top of the script.
3. `REGISTRY_TOKEN` must be a registry token. `GITHUB_TOKEN` only exists in GitHub Actions.
