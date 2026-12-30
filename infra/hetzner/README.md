# Hetzner

## Create the server

Needs Windows with winget. The script installs Terraform and the GitHub CLI if they are missing.

1. In the Hetzner Cloud console open the project, go to Security > API tokens and create a token with Read & Write.
2. From the repository root run `.\infra\hetzner\setup.ps1 -AdminUser <admin>`. `<admin>` is the name of your own user on the server. For your own domain run `.\infra\hetzner\setup.ps1 -AdminUser <admin> -Domain budget.example.com` instead.
3. Paste the API token when asked.
4. Type `yes` when Terraform asks to create the resources. Billing starts here.
5. Wait for the first boot. It takes a few minutes.
6. Log in to GitHub if the GitHub CLI asks.
7. Type `yes` when SSH asks to trust the host key.
8. Choose a `sudo` password for `<admin>` and type it twice. The script asks for it once more to finish.
9. Wait for `Server ready: <ip>`.
10. If you used your own domain, create the DNS A record the script prints. Do not create an AAAA record.
11. Back up `terraform.tfvars`, `terraform.tfstate` and `budget-manager-deploy` from `infra/hetzner`. They are not in git.
12. Deploy: see [../README.md](../README.md).

If `terraform apply` fails because the server type is unavailable, add `location = "hel1"` to `infra/hetzner/terraform.tfvars` and run the script again. Running it again keeps the existing keys and server, and sets up a server that stopped halfway.

## Change settings

Edit `infra/hetzner/terraform.tfvars`, then run `terraform apply` in `infra/hetzner`. The variables are in `variables.tf`. `domain` and `admin_ssh_public_key` only apply when the server is created.

## Change the admin key

`infra/install.ps1 -AdminKey <new key>` cannot log in with a key the server does not know. With the old key add the new public key to `~/.ssh/authorized_keys` on the server, then remove the old line. `setup.ps1` always uses `~/.ssh/id_ed25519`, so save the new key there and set `admin_ssh_public_key` in `infra/hetzner/terraform.tfvars` to its public key.

## Delete the server

Terraform will not delete it. In the Hetzner console:

1. Take a snapshot if you want to keep the data. Hetzner's daily backups are deleted with the server.
2. Turn off delete protection on the server.
3. Delete the server.
4. Delete its primary IP under Networking > Primary IPs. If you keep it for a new server, run `ssh-keygen -R <ip>`, because the new server has another host key.

## Lost Terraform state

Look up the IDs in the Hetzner console, then in `infra/hetzner`:

```powershell
terraform init
terraform import hcloud_ssh_key.admin <ssh key id>
terraform import hcloud_firewall.app <firewall id>
terraform import hcloud_primary_ip.app <primary ip id>
terraform import hcloud_server.app <server id>
terraform plan
```

`terraform plan` must not replace anything.
