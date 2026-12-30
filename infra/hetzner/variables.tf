variable "hcloud_token" {
  description = "Hetzner Cloud API token (project > Security > API tokens, read & write)"
  type        = string
  sensitive   = true
}

variable "admin_ssh_public_key" {
  description = "Public key allowed to log in as root until infra/install.ps1 has set up the server, and the key of the admin user. Only read when the server is created"
  type        = string
}

variable "deploy_ssh_public_key" {
  description = "Public key of the deploy user the GitHub workflow logs in as"
  type        = string
}

variable "domain" {
  description = "Domain pointing at the server; empty uses <ip>.sslip.io. Only read when the server is created"
  type        = string
  default     = ""
}

variable "server_type" {
  description = "Hetzner server type"
  type        = string
  default     = "cx23"
}

variable "location" {
  description = "Hetzner location (nbg1, fsn1, hel1, ...)"
  type        = string
  default     = "nbg1"
}

variable "backups" {
  description = "Daily Hetzner server backups, 7 kept (20% of the server price)"
  type        = bool
  default     = true
}

variable "ssh_source_ips" {
  description = "Addresses allowed to reach SSH; GitHub-hosted runners use changing addresses, so the deploy workflow needs it open"
  type        = list(string)
  default     = ["0.0.0.0/0"]
}
