variable "aws_region" {
  description = "AWS region (the Learner Lab only allows us-east-1 and us-west-2)"
  type        = string
  default     = "us-east-1"
}

variable "name" {
  description = "Prefix for resource names"
  type        = string
  default     = "depi-gb-cloud"
}

variable "instance_type" {
  description = "t3.medium is the largest type the Learner Lab allows (t3.large and bigger are denied)"
  type        = string
  default     = "t3.medium"
}

variable "key_name" {
  description = "Existing EC2 key pair used for SSH (the Learner Lab provides 'vockey')"
  type        = string
  default     = "vockey"
}

variable "ssh_cidr" {
  description = "Who may open an SSH connection, e.g. [\"203.0.113.7/32\"]. Key-based login only, so 0.0.0.0/0 is the lab default."
  type        = list(string)
  default     = ["0.0.0.0/0"]
}

variable "volume_size_gb" {
  description = "Root volume size"
  type        = number
  default     = 30
}

variable "keycloak_admin_password" {
  description = "Password of the Keycloak master-realm admin. Must equal vault_keycloak_admin_password in ansible/vault/keycloak.yml, because the Ansible role signs in with it."
  type        = string
  sensitive   = true
}

# Image tags on Docker Hub (mmshalll/depi-gb:<service>-<tag>). Keep in step with deploy/kubernetes/k8s/*.
variable "image_tags" {
  description = "Image tag per service"
  type        = map(string)
  default = {
    auth         = "c1332a6"
    product      = "eb334b5"
    inventory    = "c1332a6"
    supplier     = "c1332a6"
    procurement  = "c1332a6"
    reporting    = "c1332a6"
    notification = "c1332a6"
    gateway      = "c1332a6"
  }
}
