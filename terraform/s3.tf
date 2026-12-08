resource "aws_s3_bucket" "app" {
  count = var.create_app_bucket ? 1 : 0

  bucket        = "${local.name}-data-${random_id.suffix.hex}"
  force_destroy = true
}

resource "aws_s3_bucket_versioning" "app" {
  count = var.create_app_bucket ? 1 : 0

  bucket = aws_s3_bucket.app[0].id

  versioning_configuration {
    status = "Enabled"
  }
}

resource "aws_s3_bucket_server_side_encryption_configuration" "app" {
  count = var.create_app_bucket ? 1 : 0

  bucket = aws_s3_bucket.app[0].id

  rule {
    apply_server_side_encryption_by_default {
      sse_algorithm = "AES256"
    }
  }
}

resource "aws_s3_bucket_public_access_block" "app" {
  count = var.create_app_bucket ? 1 : 0

  bucket = aws_s3_bucket.app[0].id

  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}
