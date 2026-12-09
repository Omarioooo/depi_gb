terraform {
  required_version = ">= 1.5.0"

  required_providers {
    aws = {
      source  = "hashicorp/aws"
      version = ">= 5.40, < 7.0"
    }
    random = {
      source  = "hashicorp/random"
      version = "~> 3.5"
    }
  }
}

# Local state on purpose: the Learner Lab has no DynamoDB and denies S3 bucket settings.
provider "aws" {
  region = var.aws_region

  default_tags {
    tags = {
      Project   = "depi-gb"
      ManagedBy = "terraform"
    }
  }
}

data "aws_vpc" "default" {
  default = true
}

data "aws_subnets" "default" {
  filter {
    name   = "vpc-id"
    values = [data.aws_vpc.default.id]
  }

  filter {
    name   = "default-for-az"
    values = ["true"]
  }
}

data "aws_ami" "al2023" {
  most_recent = true
  owners      = ["amazon"]

  filter {
    name   = "name"
    values = ["al2023-ami-2023*-x86_64"]
  }
}

resource "random_password" "postgres" {
  length  = 24
  special = false
}

resource "random_password" "keycloak_db" {
  length  = 24
  special = false
}

resource "random_password" "rabbitmq" {
  length  = 24
  special = false
}

resource "aws_security_group" "app" {
  name        = "${var.name}-sg"
  description = "DEPI-GB: app on 80, Keycloak on 8180, SSH"
  vpc_id      = data.aws_vpc.default.id

  ingress {
    description = "Dashboard and API (gateway)"
    from_port   = 80
    to_port     = 80
    protocol    = "tcp"
    cidr_blocks = ["0.0.0.0/0"]
  }

  ingress {
    description = "Keycloak (sign-in and admin console)"
    from_port   = 8180
    to_port     = 8180
    protocol    = "tcp"
    cidr_blocks = ["0.0.0.0/0"]
  }

  ingress {
    description = "SSH"
    from_port   = 22
    to_port     = 22
    protocol    = "tcp"
    cidr_blocks = var.ssh_cidr
  }

  egress {
    from_port   = 0
    to_port     = 0
    protocol    = "-1"
    cidr_blocks = ["0.0.0.0/0"]
  }
}

# Allocated first so its address can go into Keycloak's public URL inside user_data.
resource "aws_eip" "app" {
  domain = "vpc"
}

locals {
  public_url   = "http://${aws_eip.app.public_ip}"
  keycloak_url = "http://${aws_eip.app.public_ip}:8180"
}

resource "aws_instance" "app" {
  ami                    = data.aws_ami.al2023.id
  instance_type          = var.instance_type
  key_name               = var.key_name
  subnet_id              = data.aws_subnets.default.ids[0]
  vpc_security_group_ids = [aws_security_group.app.id]

  root_block_device {
    volume_size = var.volume_size_gb
    volume_type = "gp3"
  }

  user_data_replace_on_change = true
  user_data = templatefile("${path.module}/user-data.sh.tftpl", {
    compose_b64             = base64gzip(file("${path.module}/docker-compose.yml"))
    initdb_b64              = base64gzip(file("${path.module}/init-db.sh"))
    keycloak_url            = local.keycloak_url
    postgres_password       = random_password.postgres.result
    keycloak_db_password    = random_password.keycloak_db.result
    keycloak_admin_password = var.keycloak_admin_password
    rabbitmq_password       = random_password.rabbitmq.result
    tags                    = var.image_tags
  })

  tags = { Name = var.name }
}

resource "aws_eip_association" "app" {
  instance_id   = aws_instance.app.id
  allocation_id = aws_eip.app.id
}
