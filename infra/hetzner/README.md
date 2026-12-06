# Hetzner

## Create the server

Needs Windows with winget. The script installs Terraform and the GitHub CLI if they are missing.

1. In the Hetzner Cloud console open the project, go to Security > API tokens and create a token with Read & Write.
2. From the repository root run `.\infra\hetzner\setup.ps1`. For your own domain run `.\infra\hetzner\setup.ps1 -Domain budget.example.com` instead.
3. Paste the API token when asked.
4. Type `yes` when Terraform asks to create the resources. Billing starts here.
5. Log in to GitHub if the GitHub CLI asks.
6. Wait for `Server ready: <ip>`. The first boot takes a few minutes.
7. If you used your own domain, create the DNS A record the script prints. Do not create an AAAA record.
8. Back up `terraform.tfvars`, `terraform.tfstate` and `budget-manager-deploy` from `infra/hetzner`. They are not in git.
9. Deploy: see [../README.md](../README.md).

If `terraform apply` fails because the server type is unavailable, add `location = "hel1"` to `infra/hetzner/terraform.tfvars` and run the script again. Running it again keeps the existing keys and server.

## Change settings

Edit `infra/hetzner/terraform.tfvars`, then run `terraform apply` in `infra/hetzner`. The variables are in `variables.tf`. `domain` and `admin_ssh_public_key` only apply when the server is created.

## Delete the server

Terraform will not delete it. In the Hetzner console:

1. Take a snapshot if you want to keep the data. Hetzner's daily backups are deleted with the server.
2. Turn off delete protection on the server.
3. Delete the server.
4. Delete its primary IP under Networking > Primary IPs.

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
