variable "aws_region" {
  description = "AWS region"
  type        = string
  default     = "us-east-1"
}

variable "project_name" {
  description = "Prefix for all resource names (the cluster is named <project_name>-<environment>)"
  type        = string
  default     = "depi-gb"
}

variable "environment" {
  description = "Environment name"
  type        = string
  default     = "dev"
}

variable "vpc_cidr" {
  description = "VPC CIDR block"
  type        = string
  default     = "10.0.0.0/16"
}

variable "public_subnet_cidrs" {
  description = "Public subnets, one per availability zone (NLB + NAT gateway live here)"
  type        = list(string)
  default     = ["10.0.101.0/24", "10.0.102.0/24"]
}

variable "private_subnet_cidrs" {
  description = "Private subnets, one per availability zone (worker nodes live here)"
  type        = list(string)
  default     = ["10.0.1.0/24", "10.0.2.0/24"]
}

variable "cluster_version" {
  description = "Kubernetes version (the project needs 1.30+). Check supported versions: aws eks describe-cluster-versions"
  type        = string
  default     = "1.35"
}

variable "api_public_access_cidrs" {
  description = "Who can reach the Kubernetes API from the internet. Restrict to your IP (x.x.x.x/32) when possible."
  type        = list(string)
  default     = ["0.0.0.0/0"]
}

variable "admin_principal_arns" {
  description = "IAM users/roles that get cluster-admin (kubectl) access, e.g. your teammates. Do NOT list the identity that runs terraform apply: it is admin automatically."
  type        = list(string)
  default     = []
}

variable "node_instance_types" {
  description = "Worker node instance types"
  type        = list(string)
  default     = ["t3.large"]
}

variable "node_desired_size" {
  description = "Initial number of worker nodes"
  type        = number
  default     = 3
}

variable "node_min_size" {
  description = "Minimum number of worker nodes"
  type        = number
  default     = 3
}

variable "node_max_size" {
  description = "Maximum number of worker nodes"
  type        = number
  default     = 4
}

variable "node_disk_size" {
  description = "Worker node root volume size in GB"
  type        = number
  default     = 30
}

variable "create_ecr" {
  description = "Create an ECR repository (images are currently pushed to Docker Hub: mmshalll/depi-gb)"
  type        = bool
  default     = false
}

variable "create_app_bucket" {
  description = "Create a private S3 bucket for report exports and database backups"
  type        = bool
  default     = true
}
