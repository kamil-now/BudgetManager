terraform {
  required_version = ">= 1.5"

  required_providers {
    hcloud = {
      source  = "hetznercloud/hcloud"
      version = "~> 1.50"
    }
  }
}

provider "hcloud" {
  token = var.hcloud_token
}

resource "hcloud_ssh_key" "admin" {
  name       = "budget-manager-admin"
  public_key = var.admin_ssh_public_key
}

resource "hcloud_firewall" "app" {
  name = "budget-manager"

  rule {
    direction  = "in"
    protocol   = "tcp"
    port       = "22"
    source_ips = var.ssh_source_ips
  }

  rule {
    direction  = "in"
    protocol   = "tcp"
    port       = "80"
    source_ips = ["0.0.0.0/0"]
  }

  rule {
    direction  = "in"
    protocol   = "tcp"
    port       = "443"
    source_ips = ["0.0.0.0/0"]
  }

  rule {
    direction  = "in"
    protocol   = "udp"
    port       = "443"
    source_ips = ["0.0.0.0/0"]
  }
}

# created before the server, so cloud-init gets the sslip.io domain without asking the provider for the address
resource "hcloud_primary_ip" "app" {
  name          = "budget-manager"
  type          = "ipv4"
  location    = var.location
  auto_delete = false
}

locals {
  domain = var.domain != "" ? var.domain : "${replace(hcloud_primary_ip.app.ip_address, ".", "-")}.sslip.io"
}

resource "hcloud_server" "app" {
  name         = "budget-manager"
  server_type  = var.server_type
  image        = "ubuntu-24.04"
  location     = var.location
  backups      = var.backups
  ssh_keys     = [hcloud_ssh_key.admin.id]
  firewall_ids = [hcloud_firewall.app.id]

  # against deletion in the console or API, which would take the database and its backups along; both must be equal
  delete_protection  = true
  rebuild_protection = true

  user_data = templatefile("${path.module}/../cloud-init.yaml", {
    deploy_ssh_public_key = var.deploy_ssh_public_key
    domain                = local.domain
  })

  public_net {
    ipv4_enabled = true
    ipv4         = hcloud_primary_ip.app.id
    # docker hands IPv6 connections to published ports through its userland proxy, which replaces the client address
    # the API's auth rate limiter partitions on
    ipv6_enabled = false
  }

  lifecycle {
    # these only take effect at creation; a change must not replace the server, which holds the database
    ignore_changes = [user_data, image, ssh_keys]
    # delete_protection does not stop Terraform itself
    prevent_destroy = true
  }
}
