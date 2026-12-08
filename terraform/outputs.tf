output "cluster_name" {
  description = "EKS cluster name"
  value       = aws_eks_cluster.main.name
}

output "cluster_endpoint" {
  description = "Kubernetes API endpoint"
  value       = aws_eks_cluster.main.endpoint
}

output "configure_kubectl" {
  description = "Run this to point kubectl at the cluster"
  value       = "aws eks update-kubeconfig --region ${var.aws_region} --name ${aws_eks_cluster.main.name}"
}

output "vpc_id" {
  description = "VPC ID"
  value       = aws_vpc.main.id
}

output "public_subnet_ids" {
  description = "Public subnet IDs"
  value       = aws_subnet.public[*].id
}

output "private_subnet_ids" {
  description = "Private subnet IDs"
  value       = aws_subnet.private[*].id
}

output "nat_gateway_ip" {
  description = "Public IP of the NAT gateway (outbound traffic from the nodes)"
  value       = aws_eip.nat.public_ip
}

output "ecr_repository_url" {
  description = "ECR repository URL (empty when create_ecr = false)"
  value       = var.create_ecr ? aws_ecr_repository.app[0].repository_url : ""
}

output "app_bucket" {
  description = "S3 bucket for reports/backups (empty when create_app_bucket = false)"
  value       = var.create_app_bucket ? aws_s3_bucket.app[0].bucket : ""
}
