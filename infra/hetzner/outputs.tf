output "ipv4_address" {
  description = "Public address of the server (DEPLOY_HOST secret, domain A record)"
  value       = hcloud_primary_ip.app.ip_address
}

output "server_id" {
  description = "Hetzner ID of the server, a new one for every created server"
  value       = hcloud_server.app.id
}

output "domain" {
  description = "Domain of the site (domain A record)"
  value       = local.domain
}
