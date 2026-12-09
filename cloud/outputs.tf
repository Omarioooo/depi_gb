output "public_ip" {
  description = "Elastic IP of the VM"
  value       = aws_eip.app.public_ip
}

output "app_url" {
  description = "Dashboard and API"
  value       = local.public_url
}

output "keycloak_url" {
  description = "Keycloak sign-in and admin console"
  value       = local.keycloak_url
}

output "ssh" {
  description = "SSH command (the lab key file is the .pem you download from the lab page)"
  value       = "ssh -i <path to ${var.key_name}.pem> ec2-user@${aws_eip.app.public_ip}"
}

output "setup_log" {
  description = "Watch the first-boot setup"
  value       = "ssh ... 'tail -f /var/log/depi-setup.log'"
}
