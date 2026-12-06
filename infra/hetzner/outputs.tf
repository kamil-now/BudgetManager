output "ipv4_address" {
  description = "Public address of the server (DEPLOY_HOST secret, domain A record)"
  value       = hcloud_primary_ip.app.ip_address
}
