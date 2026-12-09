> **Archived reference.** This is the root README as it was before the documentation was consolidated. It describes the Auth Service API from an earlier phase (it says the API gateway does not exist yet, which is no longer true). The current documentation is the root `README.md`.

# Inventory Management System

Multi-service inventory system. This repository currently contains the
authentication service, the Product and Inventory APIs, and a Procurement
project that is still a template.

## Authentication architecture (current phase)

Keycloak is the Identity Provider and token issuer. `KeycloakAuthService` is the
authentication interface used by the frontend and by Postman. It registers and
logs users in through Keycloak and returns Keycloak's access and refresh tokens.

The API Gateway is **not implemented**. Product, Inventory, and Procurement do
**not** validate JWTs or talk to Keycloak in this phase. They must not be exposed
publicly until the future Gateway is in place.

```text
Frontend / Postman
        |
        |  register, login, refresh, logout
        v
KeycloakAuthService (http://localhost:5080)
        |
        |  Keycloak Admin API + token endpoint
        v
Keycloak (http://localhost:8180)
        ^
        |  future: JWKS / token validation
        |
Future API Gateway  ---->  Product / Inventory / Procurement
                           (business APIs only in this phase)
```

## Component responsibilities

| Component | Current responsibility |
|---|---|
| Keycloak | Identity provider, password storage, realm roles, token issuance, JWKS |
| `KeycloakAuthService` | Registration, login, refresh, authenticated logout, current profile, password change, admin user/role APIs; Keycloak-backed, no local database |
| Frontend / Postman | Calls Auth Service, stores tokens, sends `Authorization: Bearer <access_token>` to authenticated APIs |
| Product / Inventory | Business endpoints only; no JWT validation or Keycloak integration in this phase |
| Procurement | No API implementation yet; only project scaffolding |
| Future API Gateway | Validates JWT signature/issuer/audience/expiry, reads identity and roles, applies central policies, forwards trusted identity context |

Authentication and authorization are separate concerns. A valid token proves
identity; it does not automatically grant permission for every operation.
Business-specific authorization must be deliberately assigned to the appropriate
layer (Gateway policy or service logic) when that layer is implemented.

## Implemented Auth Service endpoints

Base URL in local Compose: `http://localhost:5080`.

| Method | Route | Access |
|---|---|---|
| POST | `/api/auth/register` | Anonymous |
| POST | `/api/auth/login` | Anonymous |
| POST | `/api/auth/refresh-token` | Anonymous (refresh token is the credential) |
| POST | `/api/auth/logout` | **Authenticated** + refresh token in body |
| GET | `/api/auth/me` | Authenticated |
| PUT | `/api/password/change` | Authenticated |
| GET | `/api/admin/users?page=1&pageSize=10` | `system_administrator` |
| GET | `/api/admin/users/{id}` | `system_administrator` |
| PUT | `/api/admin/users/{id}` | `system_administrator` |
| DELETE | `/api/admin/users/{id}` | `system_administrator` |
| POST | `/api/roles` | `system_administrator` |
| GET | `/api/roles` | `system_administrator` |
| GET | `/api/roles/{id}` | `system_administrator` |
| PUT | `/api/roles/{id}` | `system_administrator` |
| DELETE | `/api/roles/{id}` | `system_administrator` |
| GET | `/api/users/{userId}/roles` | `system_administrator` |
| POST | `/api/users/{userId}/roles/{roleName}` | `system_administrator` |
| DELETE | `/api/users/{userId}/roles/{roleName}` | `system_administrator` |

Product and Inventory expose business endpoints, but they are currently
**unauthenticated**. See their `.http` files:

- `backend/services/Product/Product.http`
- `backend/services/Inventory/Inventory.http`

Procurement has no HTTP endpoints yet.

## Registration

`POST /api/auth/register` accepts:

```json
{
  "username": "jane.doe",
  "email": "jane.doe@example.com",
  "password": "<test-password>",
  "firstName": "Jane",
  "lastName": "Doe"
}
```

The Auth Service:

1. Creates the user in Keycloak through the Admin REST API with a non-temporary
   password and `emailVerified = true`.
2. Assigns the realm role `staff`.
3. Returns `201 Created` with `ApiResponse<UserResponse>`.

It has no local user table: Keycloak is the identity store. Duplicate values
return `409`; invalid input returns `422`. There is no email-verification flow.

## Login (temporary Direct Access Grant)

`POST /api/auth/login` accepts:

```json
{
  "username": "jane.doe",
  "password": "<test-password>"
}
```

The Auth Service forwards the credentials to Keycloak's token endpoint using
`grant_type=password` (Direct Access Grant) and returns
`ApiResponse<LoginResponse>` with:

- `accessToken`
- `refreshToken`
- `expiresIn`
- `refreshExpiresIn`
- `tokenType`

This is a **temporary development/testing flow**, not the intended browser login
for production. It does not support MFA, conditional OTP, consent, or custom
Keycloak authentication flows.

## Refresh token

`POST /api/auth/refresh-token` accepts:

```json
{
  "refreshToken": "{{refresh_token}}"
}
```

It exchanges the refresh token at Keycloak's token endpoint and returns a new
token response. Invalid or expired refresh tokens return `401`.

## Logout

Logout is **authenticated** and requires both the access token and the refresh
token:

```http
POST /api/auth/logout
Authorization: Bearer <access_token>
Content-Type: application/json

{
  "refreshToken": "<refresh_token>"
}
```

The Auth Service forwards the refresh token to Keycloak's logout endpoint and
returns `204 No Content`.

Important limitation: revoking a refresh token does not necessarily invalidate
an already-issued access token immediately. Access tokens generally remain valid
until their expiration unless an additional revocation strategy is implemented.

## Current user and password change

```http
GET /api/auth/me
Authorization: Bearer <access_token>
```

Returns the local profile plus the user's current Keycloak realm roles.

```http
PUT /api/password/change
Authorization: Bearer <access_token>
Content-Type: application/json

{
  "currentPassword": "<current>",
  "newPassword": "<new>"
}
```

The service verifies the current password against Keycloak, then resets the
password through the Keycloak Admin API. It returns `204 No Content`.

## Roles and authorization

The application expects these realm roles, defined in
`KeycloakAuthService.Domain/Common/DefaultRoles.cs`:

- `system_administrator`
- `manager`
- `staff`

The Ansible `keycloak` role provisions `staff` and `system_administrator`.
`manager` is part of the application's role model but is not currently listed in
`keycloak_realm_roles`; add it there if it is required. The application never
creates, renames, deletes, or modifies Keycloak roles. Public registration
assigns `staff` only.

Authorization currently exists only in the Auth Service:

- `[Authorize]` for current-user, password change, and logout.
- `[Authorize(Roles = "system_administrator")]` for admin user and role APIs.

Product, Inventory, and Procurement currently have no authorization rules. The
future Gateway may enforce centralized role-based policies, but business-specific
permissions must be assigned deliberately to the Gateway or the owning service.

## Postman testing

Set these Postman variables:

```text
auth_base_url = http://localhost:5080
access_token  = <from login response data.accessToken>
refresh_token = <from login response data.refreshToken>
```

### Register

```http
POST {{auth_base_url}}/api/auth/register
Content-Type: application/json

{
  "username": "jane.doe",
  "email": "jane.doe@example.com",
  "password": "<test-password>",
  "firstName": "Jane",
  "lastName": "Doe"
}
```

### Login

```http
POST {{auth_base_url}}/api/auth/login
Content-Type: application/json

{
  "username": "jane.doe",
  "password": "<test-password>"
}
```

Copy `data.accessToken` and `data.refreshToken` from the response.

### Authenticated profile

```http
GET {{auth_base_url}}/api/auth/me
Authorization: Bearer {{access_token}}
```

### Refresh

```http
POST {{auth_base_url}}/api/auth/refresh-token
Content-Type: application/json

{
  "refreshToken": "{{refresh_token}}"
}
```

### Logout

```http
POST {{auth_base_url}}/api/auth/logout
Authorization: Bearer {{access_token}}
Content-Type: application/json

{
  "refreshToken": "{{refresh_token}}"
}
```

### Admin example

```http
GET {{auth_base_url}}/api/admin/users?page=1&pageSize=10
Authorization: Bearer {{access_token}}
```

The token must belong to a user with the `system_administrator` realm role.

### Business endpoints

Product and Inventory currently accept requests without tokens. These examples
are included for local development only; they must not be exposed publicly until
the Gateway exists:

```http
GET http://localhost:5249/api/products
Accept: application/json
```

```http
GET http://localhost:5250/api/inventory
Accept: application/json
```

When the services run through Compose, the declared host ports are `5081`
(Product) and `5082` (Inventory); local `dotnet run` uses `5249` and `5250`.
Procurement has no endpoints to test.

## Configuration

### Configuration sources

- `.env` — local Compose interpolation only. It is not mounted into containers
  as a whole.
- `docker-compose.yml` — maps selected `.env` values to container environment
  variables.
- `appsettings.json` — non-secret defaults, including the internal Keycloak URL
  used in containers.
- `appsettings.Development.json` — local development overrides, including the
  local Keycloak URL.
- Environment variables — deployment-specific values and secrets. Use the .NET
  double-underscore convention, for example `Keycloak__ClientSecret`.

### Auth Service mapping

| `.env` / Compose variable | Application configuration key | Notes |
|---|---|---|
| `KEYCLOAK_REALM` | `Keycloak:Realm` | `inventory-realm` |
| `KEYCLOAK_CLIENT_ID` | `Keycloak:ClientId` | `inventory-client`; Direct Access Grant client |
| `KEYCLOAK_CLIENT_SECRET` | `Keycloak:ClientSecret` | Generated by Keycloak; never commit a real value |
| `KEYCLOAK_ADMIN_CLIENT_ID` | `Keycloak:AdminClientId` | `inventory-admin-client`; service-account client for the Admin API |
| `KEYCLOAK_ADMIN_CLIENT_SECRET` | `Keycloak:AdminClientSecret` | Generated by Keycloak; never commit a real value |
| `KEYCLOAK_AUDIENCE` | `Keycloak:Audience` | Must match the real access-token `aud` claim |
| `KEYCLOAK_PUBLIC_URL` + `KEYCLOAK_REALM` | `Keycloak:Issuer` | Composed by Compose as the public issuer URL |
| `AUTH_SERVICE_HOST_PORT` | Host port only | Published container port |

`Keycloak:BaseUrl` is not set by Compose. `appsettings.json` uses
`http://keycloak:8080` for containers, and
`appsettings.Development.json` overrides it with `http://localhost:8180` for
local `dotnet run`. A deployment can override it with `Keycloak__BaseUrl`.

### Keycloak internal vs public URL

- Inside Docker, Auth Service reaches Keycloak at `http://keycloak:8080`.
- Browsers and local tools reach Keycloak at `http://localhost:8180`.
- Tokens carry the public issuer configured through `Keycloak:Issuer`
  (`${KEYCLOAK_PUBLIC_URL}/realms/${KEYCLOAK_REALM}`).
- Do not use `localhost` from inside the Auth Service container to reach
  Keycloak.

### Placeholder values

- `KEYCLOAK_AUDIENCE` / `Keycloak:Audience` ships as `inventory-app`, matching
  the audience mapper the Ansible role attaches to `inventory-client`.
- All passwords and client secrets in `.env.example` are placeholders.
- Keycloak generates the `inventory-client` and `inventory-admin-client`
  secrets. The Ansible `keycloak` role retrieves them and writes them, with the
  client IDs, to the untracked `.env`. See `ansible/README.md`.
- `KEYCLOAK_INTERNAL_URL` and `KEYCLOAK_MANAGEMENT_HOST_PORT` exist in
  `.env.example` but are not currently consumed by `docker-compose.yml`.

## Current service startup

- The default Compose services are PostgreSQL and Keycloak.
- `auth-service`, `product`, `inventory`, and `procurement` are behind the
  `pending` profile.
- Product and Inventory currently have no Dockerfiles; run them locally with
  `dotnet run` until those files are added.
- Auth Service migrations are applied manually; it does not migrate at startup.

## Future API Gateway

The Gateway is intentionally postponed. When introduced, it should:

- Validate access-token signatures using Keycloak JWKS.
- Validate issuer, audience, and expiration.
- Read identity and realm-role claims.
- Apply centralized authentication and access policies where appropriate.
- Forward authenticated requests to the appropriate microservice.
- Pass trusted identity context through a secured internal mechanism.

Microservices must not trust identity headers supplied by external clients. When
the Gateway is introduced, Product, Inventory, and Procurement should not need
direct Keycloak integration or duplicate JWT-validation configuration.

## Future login flow: Authorization Code + PKCE

The intended browser login is Authorization Code Flow with PKCE. It is not
implemented in this task. No BFF or cookie-based session is planned.

The migration must preserve the token contract used by downstream services:
issuer, audience, signing keys, and role claims. If that contract is preserved,
the future Gateway and microservices do not need to change how they validate
tokens.

## Security limitations in the current phase

- Direct Access Grant sends the user password to the Auth Service and then to
  Keycloak; it is temporary development/testing tooling.
- MFA, conditional OTP, consent, and custom Keycloak flows are not supported by
  this login method.
- Logout revokes the refresh token; already-issued access tokens remain valid
  until expiry.
- Product, Inventory, and Procurement have no authentication or authorization.
  They are not production-ready and must only be reached through the future
  secured Gateway.
- No API Gateway, Authorization Code + PKCE, BFF, cookie sessions, or
  distributed JWT validation is implemented.
- Real passwords, client secrets, and tokens must stay in environment variables
  or user secrets, never in source or README files.

## Related documentation

- `backend/services/KeycloakAuthService/README.md` — Auth Service details,
  Keycloak client/realm setup, migrations, and local development.
- `backend/services/KeycloakAuthService/KeycloakAuthService.API/KeycloakAuthService.API.http`
  — Auth Service request examples.
- `backend/services/Product/Product.http` — Product request examples.
- `backend/services/Inventory/Inventory.http` — Inventory request examples.



## Ansible Infrastructure Automation

The `ansible/` directory provisions the PostgreSQL databases and roles, and the
Keycloak realm, clients, and roles used by the stack. It does not start or
restart containers.

```text
ansible/
├── ansible.cfg
├── inventory/
│   └── development/
│       └── inventory.ini
├── playbooks/
│   ├── postgres.yml
│   └── keycloak.yml
├── roles/
│   ├── postgres/
│   └── keycloak/
├── collections/
│   └── requirements.yml
└── vault/
    ├── database.yml   # encrypted; never commit plaintext
    └── keycloak.yml   # encrypted; never commit plaintext
```

- `ansible.cfg` — default development inventory and local-run defaults.
- `inventory/development/inventory.ini` — `database_servers` and
  `keycloak_servers` groups, both using `ansible_connection=local`.
- `playbooks/postgres.yml` — creates one database and login role per service.
- `playbooks/keycloak.yml` — creates `inventory-realm`, `inventory-client`,
  `inventory-admin-client`, the realm roles, and the admin client's
  `realm-management` roles. It then syncs the generated client IDs and secrets
  into the untracked `.env` used by Docker Compose.
- `collections/requirements.yml` — pinned `community.postgresql` and
  `middleware_automation.keycloak` requirements.

See `ansible/README.md` for prerequisites, Vault setup, and the exact run
commands.