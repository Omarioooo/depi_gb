# Terraform - AWS infrastructure for depi-gb (Smart Inventory Management System)

Implements the cloud design in `documentation/diagrams/cloud-cluster.drawio`:

| Diagram element | Terraform file |
|---|---|
| VPC 10.0.0.0/16, 2 AZs, public (10.0.101/102.0/24) + private (10.0.1/2.0/24) subnets, Internet gateway, NAT gateway | `vpc.tf` |
| EKS control plane (managed by AWS) | `eks.tf` |
| Managed node group: 3 x t3.large (EC2) spread over both zones | `eks.tf` |
| IAM roles for the cluster and the nodes | `iam.tf` |
| EBS CSI driver add-on + IAM role (OIDC / IRSA) for gp3 volumes | `addons.tf` |
| ECR repository (optional, off by default) | `ecr.tf` |
| S3 bucket for reports/backups | `s3.tf` |
| Terraform state in S3 (+ DynamoDB lock) | `bootstrap/` |

Not in Terraform (installed by the Helm/Argo CD steps in `deploy/kubernetes/README.md`):
Traefik (its Service creates the Network Load Balancer), Argo CD, PostgreSQL, RabbitMQ,
Keycloak, Jenkins, Prometheus/Grafana and the application services.

Not included yet: Route 53 + ACM (needs a domain name the team owns) and the GitHub OIDC role
(CI runs in Jenkins and pushes to Docker Hub, so it is not needed today).

## Prerequisites
Terraform >= 1.5, AWS CLI configured (`aws configure`), kubectl, Helm.

## 1. Create the remote state (once)
```bash
cd terraform/bootstrap
terraform init
terraform apply
terraform output -raw backend_hcl > ../backend.hcl
```

## 2. Create the cluster
```bash
cd ..                                            # terraform/
cp terraform.tfvars.example terraform.tfvars     # edit if needed
terraform init -backend-config=backend.hcl
terraform validate
terraform plan
terraform apply                                  # EKS takes ~15 minutes
$(terraform output -raw configure_kubectl)
kubectl get nodes                                # expect 3 Ready nodes
```

## 3. One-time cluster setup
```bash
kubectl patch storageclass gp2 -p '{"metadata":{"annotations":{"storageclass.kubernetes.io/is-default-class":"false"}}}'
kubectl apply -f storageclass-standard.yaml
```
Then follow "Install order" in `deploy/kubernetes/README.md`.

Note for the Traefik owner: to get a Network Load Balancer (not a Classic one), add the annotation
`service.beta.kubernetes.io/aws-load-balancer-type: "nlb"` to the Traefik Service in
`helm/traefik/values-k8s.yaml`.

## 4. Destroy (important - avoids charges)
Resources created by Kubernetes (the load balancer and EBS volumes) are not tracked by Terraform and
will block deleting the VPC. Remove them first:
```bash
helm uninstall traefik -n traefik          # deletes the NLB
kubectl delete pvc --all -A                # deletes the EBS volumes
cd terraform && terraform destroy
```
Approximate cost while running: ~US$0.40/hour (EKS control plane + NAT + 3 x t3.large), plus the load balancer and volumes.

## Notes
- Teammates get kubectl access by adding their IAM ARNs to `admin_principal_arns`.
- Never commit `terraform.tfvars`, `backend.hcl`, `*.tfstate` or keys (they are git-ignored).
