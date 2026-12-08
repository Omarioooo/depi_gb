data "aws_availability_zones" "available" {
  state = "available"
}

locals {
  name = "${var.project_name}-${var.environment}"
  azs  = slice(data.aws_availability_zones.available.names, 0, length(var.public_subnet_cidrs))
}

resource "random_id" "suffix" {
  byte_length = 4
}
