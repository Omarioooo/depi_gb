# Keycloak Auth Service

Authentication and user-administration microservice for the Inventory Management
System. Keycloak owns authentication, passwords, tokens and roles. This service
owns a small local `User` table and exposes a consistent REST API in front of
Keycloak.

This is the only service that talks to Keycloak in the current phase. Product,
Inventory, and Procurement contain business APIs only; they do not validate JWTs
or integrate with Keycloak yet. The API Gateway and distributed JWT validation
are postponed.

## Table of Contents

- [What this service does](#what-this-service-does)
- [Project structure](#project-structure)
- [Databases](#databases)
- [Authentication and headers](#authentication-and-headers)
- [Response envelope and error model](#response-envelope-and-error-model)
- [Complete endpoint reference](#complete-endpoint-reference)
  - [Auth endpoints](#auth-endpoints)
  - [Password endpoints](#password-endpoints)
  - [Admin user endpoints](#admin-user-endpoints)
  - [Role endpoints](#role-endpoints)
- [Postman setup](#postman-setup)
- [Postman workflow and test scripts](#postman-workflow-and-test-scripts)
- [Configuration](#configuration)
- [Keycloak provisioning](#keycloak-provisioning)
- [Run with Docker Compose](#run-with-docker-compose)
- [Migrations](#migrations)
- [Run locally without Docker](#run-locally-without-docker)
- [Build and test](#build-and-test)
- [Design notes and limitations](#design-notes-and-limitations)

## What this service does

- Registers users in Keycloak and stores a linked local profile (`KeycloakId`).
- Logs users in, refreshes tokens and logs users out through Keycloak.
- Returns the current user's profile and roles (`/api/auth/me`).
- Changes the current user's password.
- Manages realm roles and user role assignments.
- Provides admin user management.
- Wraps every response in one `ApiResponse<T>` envelope.

It does **not** store passwords, issue JWTs itself, or keep a local roles table.
Keycloak is the source of truth for both.

## Project structure

```text
KeycloakAuthService/
├── KeycloakAuthService.Domain/          User entity, DefaultRoles constants
├── KeycloakAuthService.Application/     DTOs, interfaces, services, ApiResponse
├── KeycloakAuthService.Infrastructure/  EF Core + PostgreSQL, Keycloak Admin API client
├── KeycloakAuthService.API/             Controllers, JWT setup, middleware, Program.cs
├── KeycloakAuthService.Tests/           xUnit + FakeItEasy unit and API tests
├── Dockerfile
└── KeycloakAuthService.slnx
```

Dependencies point inward only: `API -> Infrastructure -> Application -> Domain`.

## Databases

One PostgreSQL instance, one logically independent database per service:

| Database | Owner | Contents |
|---|---|---|
| `auth_db` | this service | `Users` table only |
| `keycloak_db` | Keycloak | Keycloak's internal tables |
| `product_db` | Product service | Product tables |
| `inventory_db` | Inventory service | Stock tables |

There are no shared tables, joins or cross-database foreign keys. This service
reads its connection string from `ConnectionStrings:AuthDb` only and never
connects to another service's database.

## Authentication and headers

All authenticated endpoints require a Keycloak-issued access token sent as a
Bearer header:

```http
Authorization: Bearer {{access_token}}
Content-Type: application/json
```

Obtain `access_token` from the Login response body field `data.accessToken`.
Save it as a Postman environment variable and reuse it on every authenticated
request.

| Endpoint | Authentication | Credential |
|---|---|---|
| `POST /api/auth/register` | Anonymous | none |
| `POST /api/auth/login` | Anonymous | none |
| `POST /api/auth/refresh-token` | Anonymous | refresh token in body |
| `POST /api/auth/logout` | Bearer + body | `Authorization: Bearer <access_token>` + `refreshToken` |
| `GET /api/auth/me` | Bearer | `Authorization: Bearer <access_token>` |
| `PUT /api/password/change` | Bearer | `Authorization: Bearer <access_token>` |
| `GET /api/admin/users*` | Bearer + `system_administrator` | `Authorization: Bearer <access_token>` |
| `PUT /api/admin/users/{id}` | Bearer + `system_administrator` | `Authorization: Bearer <access_token>` |
| `DELETE /api/admin/users/{id}` | Bearer + `system_administrator` | `Authorization: Bearer <access_token>` |
| `POST /api/roles` | Bearer + `system_administrator` | `Authorization: Bearer <access_token>` |
| `GET /api/roles*` | Bearer + `system_administrator` | `Authorization: Bearer <access_token>` |
| `PUT /api/roles/{id}` | Bearer + `system_administrator` | `Authorization: Bearer <access_token>` |
| `DELETE /api/roles/{id}` | Bearer + `system_administrator` | `Authorization: Bearer <access_token>` |
| `GET /api/users/{userId}/roles` | Bearer + `system_administrator` | `Authorization: Bearer <access_token>` |
| `POST /api/users/{userId}/roles/{roleName}` | Bearer + `system_administrator` | `Authorization: Bearer <access_token>` |
| `DELETE /api/users/{userId}/roles/{roleName}` | Bearer + `system_administrator` | `Authorization: Bearer <access_token>` |

**Logout is authenticated.** Do not call it without the Bearer header; it will
return `401`. It also requires the refresh token in the request body.

**Authentication vs authorization.** A valid token identifies a user; it does
not grant every operation. Admin user and role endpoints additionally require
the `system_administrator` realm role.

## Response envelope and error model

Every JSON response uses the shared `ApiResponse<T>` envelope:

```json
{
  "success": true,
  "message": "Users retrieved successfully.",
  "data": { ... },
  "errors": [],
  "statusCode": 200,
  "meta": null
}
```

| Field | Type | Always present? |
|---|---|---|
| `success` | boolean | yes |
| `message` | string | yes |
| `data` | T (or null) | yes |
| `errors` | string[] | yes (populated mainly on 422) |
| `statusCode` | integer | yes; matches the HTTP status |
| `meta` | object | yes; only populated for paged lists |

- `204` responses have **no body**.
- Validation errors return `422` with a populated `errors` list.
- Unknown routes return `404`; `401` is "Authentication is required."; `403` is
  "You do not have permission to access this resource."; `405` is method not
  allowed; unhandled exceptions return `500`.
- Stack traces and upstream Keycloak error bodies are logged, never returned to
  the client.

## Complete endpoint reference

All routes are relative to the service base URL. Routes are case-insensitive;
examples below use lowercase.

### Auth endpoints

#### Register a new user

Creates a user in Keycloak, assigns a realm role, and stores a linked local
profile. The role is optional and defaults to `staff`.

| Item | Value |
|---|---|
| Method | `POST` |
| Route | `/api/auth/register` (optional `?role=staff`) |
| Authentication | Anonymous |
| Content-Type | `application/json` |

**Query parameters**

| Parameter | Type | Required | Default | Notes |
|---|---|---|---|---|
| `role` | string | no | `staff` | Trimmed before use. Public registration may only assign `staff`. |

**Role resolution**

| Value | Result |
|---|---|
| omitted, empty, or whitespace-only | `staff` |
| `staff` | `staff` |
| `manager` | `403 Forbidden` — privileged role |
| `system_administrator` | `403 Forbidden` — privileged role |
| anything else | `400 Bad Request` — unsupported role |

Role names are case-sensitive, matching Keycloak.

**Request body**

```json
{
  "username": "jane.doe",
  "email": "jane.doe@example.com",
  "password": "<test-password>",
  "firstName": "Jane",
  "lastName": "Doe"
}
```

| Field | Type | Required | Constraints |
|---|---|---|---|
| `username` | string | yes | 3–100 chars (trimmed), no leading/trailing significance beyond trim |
| `email` | string | yes | valid email format, max 256 chars |
| `password` | string | yes | min 8 chars |
| `firstName` | string | no | max 100 chars |
| `lastName` | string | no | max 100 chars |

**Success response — 201 Created**

```json
{
  "success": true,
  "message": "User registered successfully.",
  "data": {
    "id": "11111111-1111-1111-1111-111111111111",
    "username": "jane.doe",
    "email": "jane.doe@example.com",
    "firstName": "Jane",
    "lastName": "Doe"
  },
  "errors": [],
  "statusCode": 201,
  "meta": null
}
```

**Example — default role (`staff`)**

```http
POST {{baseUrl}}/api/auth/register
Content-Type: application/json

{
  "username": "jane.doe",
  "email": "jane.doe@example.com",
  "password": "<test-password>",
  "firstName": "Jane",
  "lastName": "Doe"
}
```

**Example — explicit role (`staff`)**

```http
POST {{baseUrl}}/api/auth/register?role=staff
Content-Type: application/json

{
  "username": "jane.doe",
  "email": "jane.doe@example.com",
  "password": "<test-password>",
  "firstName": "Jane",
  "lastName": "Doe"
}
```

**Example — rejected privileged role (`manager`)**

```http
POST {{baseUrl}}/api/auth/register?role=manager
Content-Type: application/json

{
  "username": "jane.doe",
  "email": "jane.doe@example.com",
  "password": "<test-password>"
}
```

Response — `403 Forbidden`:

```json
{
  "success": false,
  "message": "Assigning the 'manager' role is not allowed during public registration.",
  "data": null,
  "errors": [],
  "statusCode": 403,
  "meta": null
}
```

**Common errors**

| Status | Reason |
|---|---|
| `400` | `Role '<name>' is not supported.` (unknown role name) |
| `403` | `Assigning the '<role>' role is not allowed during public registration.` |
| `409` | `Username is already taken.` (local duplicate) |
| `409` | `Email is already registered.` (local duplicate) |
| `409` | `A user with the same username or email already exists.` (Keycloak conflict) |
| `422` | Validation failed (see `errors` list) |
| `500` | Local user could not be saved (Keycloak user is rolled back) |
| `502` | Role could not be assigned (Keycloak user is rolled back) |

Behavior notes:

- Username and email are trimmed before the duplicate check.
- `role` is trimmed. Omitted, empty, or whitespace-only values resolve to `staff`.
- Public registration may only assign `staff`. `manager` and `system_administrator`
  are rejected with `403`, so an anonymous caller can never self-assign a
  privileged role. Unsupported names are rejected with `400`.
- The role check is enforced in the service layer, not in the controller.
- Registration never creates, renames, or deletes Keycloak roles.
- If role assignment or saving the local user fails after the Keycloak user was
  created, the service attempts to delete the Keycloak user (compensation).

#### Login (temporary Direct Access Grant)

Forwards the username and password to Keycloak's token endpoint using
`grant_type=password` and returns Keycloak's access and refresh tokens.

| Item | Value |
|---|---|
| Method | `POST` |
| Route | `/api/auth/login` |
| Authentication | Anonymous |
| Content-Type | `application/json` |

**Request body**

```json
{
  "username": "jane.doe",
  "password": "<test-password>"
}
```

| Field | Type | Required | Constraints |
|---|---|---|---|
| `username` | string | yes | trimmed before the request |
| `password` | string | yes | sent as-is |

**Success response — 200 OK**

```json
{
  "success": true,
  "message": "Login successful.",
  "data": {
    "accessToken": "eyJ...",
    "refreshToken": "eyJ...",
    "expiresIn": 300,
    "refreshExpiresIn": 1800,
    "tokenType": "Bearer"
  },
  "errors": [],
  "statusCode": 200,
  "meta": null
}
```

Save `data.accessToken` as `access_token` and `data.refreshToken` as
`refresh_token` in your Postman environment.

**Common errors**

| Status | Reason |
|---|---|
| `401` | `Invalid username or password.` |
| `422` | Missing or empty `username` / `password` |
| `502` | Direct access grant not enabled for the configured client |
| `502` | Keycloak could not be reached or another upstream failure |

Behavior notes:

- This is a **temporary development/testing flow** (Resource Owner Password
  Credentials). It does not support MFA, conditional OTP, consent, or custom
  Keycloak authentication flows.
- The intended browser flow is Authorization Code Flow with PKCE (future).

#### Refresh token

Exchanges a refresh token at Keycloak's token endpoint and returns a new token
response.

| Item | Value |
|---|---|
| Method | `POST` |
| Route | `/api/auth/refresh-token` |
| Authentication | Anonymous (refresh token is the credential) |
| Content-Type | `application/json` |

**Request body**

```json
{
  "refreshToken": "{{refresh_token}}"
}
```

| Field | Type | Required |
|---|---|---|
| `refreshToken` | string | yes |

**Success response — 200 OK**

Same shape as Login:

```json
{
  "success": true,
  "message": "Token refreshed successfully.",
  "data": {
    "accessToken": "eyJ...",
    "refreshToken": "eyJ...",
    "expiresIn": 300,
    "refreshExpiresIn": 1800,
    "tokenType": "Bearer"
  },
  "errors": [],
  "statusCode": 200,
  "meta": null
}
```

**Common errors**

| Status | Reason |
|---|---|
| `401` | `The refresh token is invalid or has expired.` |
| `422` | `refreshToken` missing or empty |
| `502` | Keycloak upstream failure |

#### Logout

Revokes the refresh token through Keycloak's logout endpoint. **Authenticated.**

| Item | Value |
|---|---|
| Method | `POST` |
| Route | `/api/auth/logout` |
| Authentication | Bearer token required |
| Content-Type | `application/json` |

**Headers**

```http
Authorization: Bearer {{access_token}}
Content-Type: application/json
```

**Request body**

```json
{
  "refreshToken": "{{refresh_token}}"
}
```

| Field | Type | Required |
|---|---|---|
| `refreshToken` | string | yes |

**Success response — 204 No Content**

No body.

**Common errors**

| Status | Reason |
|---|---|
| `401` | Missing or invalid Bearer token |
| `502` | Keycloak upstream failure (logged; logout still treated as complete) |

Behavior notes:

- The Bearer access token is required even though the refresh token is what gets
  revoked.
- Logout revokes the refresh token; already-issued access tokens remain valid
  until they expire unless an additional revocation strategy is implemented.

#### Get current user (me)

Returns the local profile plus the user's current Keycloak realm roles.

| Item | Value |
|---|---|
| Method | `GET` |
| Route | `/api/auth/me` |
| Authentication | Bearer token required |
| Content-Type | not applicable |

**Headers**

```http
Authorization: Bearer {{access_token}}
```

**Success response — 200 OK**

```json
{
  "success": true,
  "message": "User profile retrieved successfully.",
  "data": {
    "id": "11111111-1111-1111-1111-111111111111",
    "keycloakId": "22222222-2222-2222-2222-222222222222",
    "username": "jane.doe",
    "email": "jane.doe@example.com",
    "firstName": "Jane",
    "lastName": "Doe",
    "roles": ["staff"]
  },
  "errors": [],
  "statusCode": 200,
  "meta": null
}
```

| Field | Type | Notes |
|---|---|---|
| `id` | GUID | local `auth_db.Users` id |
| `keycloakId` | GUID | Keycloak user id |
| `username` | string | |
| `email` | string | |
| `firstName` | string | |
| `lastName` | string | |
| `roles` | string[] | Keycloak realm roles read on demand |

**Common errors**

| Status | Reason |
|---|---|
| `401` | Missing or invalid Bearer token |
| `404` | Local user profile not found for the token's Keycloak id |

### Password endpoints

#### Change password

Verifies the current password against Keycloak, then resets it through the
Keycloak Admin API. **Authenticated.**

| Item | Value |
|---|---|
| Method | `PUT` |
| Route | `/api/password/change` |
| Authentication | Bearer token required |
| Content-Type | `application/json` |

**Headers**

```http
Authorization: Bearer {{access_token}}
Content-Type: application/json
```

**Request body**

```json
{
  "currentPassword": "<current-password>",
  "newPassword": "<new-password>"
}
```

| Field | Type | Required | Constraints |
|---|---|---|---|
| `currentPassword` | string | yes | verified against Keycloak |
| `newPassword` | string | yes | min 8 chars |

**Success response — 204 No Content**

No body.

**Common errors**

| Status | Reason |
|---|---|
| `400` | `Current password is incorrect.` |
| `401` | Missing or invalid Bearer token |
| `404` | User not found in Keycloak |
| `422` | Missing fields or `newPassword` shorter than 8 chars |
| `502` | Keycloak Admin API failure |

### Admin user endpoints

All admin endpoints require the `system_administrator` realm role in addition to
a valid Bearer token.

#### List users

| Item | Value |
|---|---|
| Method | `GET` |
| Route | `/api/admin/users?page=1&pageSize=10` |
| Authentication | Bearer + `system_administrator` |

**Query parameters**

| Parameter | Type | Default | Constraints |
|---|---|---|---|
| `page` | integer | 1 | values < 1 are treated as 1 |
| `pageSize` | integer | 10 | values < 1 become 10; values > 100 become 100 |

**Success response — 200 OK**

```json
{
  "success": true,
  "message": "Users retrieved successfully.",
  "data": [
    {
      "id": "11111111-1111-1111-1111-111111111111",
      "username": "jane.doe",
      "email": "jane.doe@example.com",
      "firstName": "Jane",
      "lastName": "Doe"
    }
  ],
  "errors": [],
  "statusCode": 200,
  "meta": {
    "page": 1,
    "pageSize": 10,
    "totalCount": 1,
    "totalPages": 1
  }
}
```

#### Get one user

| Item | Value |
|---|---|
| Method | `GET` |
| Route | `/api/admin/users/{id:guid}` |
| Authentication | Bearer + `system_administrator` |

**Path parameter**

| Parameter | Type | Required |
|---|---|---|
| `id` | GUID | yes |

**Success response — 200 OK**

```json
{
  "success": true,
  "message": "User retrieved successfully.",
  "data": {
    "id": "11111111-1111-1111-1111-111111111111",
    "username": "jane.doe",
    "email": "jane.doe@example.com",
    "firstName": "Jane",
    "lastName": "Doe"
  },
  "errors": [],
  "statusCode": 200,
  "meta": null
}
```

**Common errors**

| Status | Reason |
|---|---|
| `401` / `403` | not authenticated or not `system_administrator` |
| `404` | user not found |

#### Update a user

| Item | Value |
|---|---|
| Method | `PUT` |
| Route | `/api/admin/users/{id:guid}` |
| Authentication | Bearer + `system_administrator` |
| Content-Type | `application/json` |

**Path parameter**

| Parameter | Type | Required |
|---|---|---|
| `id` | GUID | yes |

**Request body**

`email` is optional. Omit it (or send `null`) to leave the current email unchanged.

```json
{
  "email": "jane.doe@example.com",
  "firstName": "Jane",
  "lastName": "Doe"
}
```

To update only the names, omit `email`:

```json
{
  "firstName": "Jane",
  "lastName": "Doe"
}
```

| Field | Type | Required | Constraints |
|---|---|---|---|
| `email` | string | no | if provided: valid email, max 256 chars |
| `firstName` | string | no | max 100 chars |
| `lastName` | string | no | max 100 chars |

> **Username is immutable.** It is set during registration and cannot be changed
> through this endpoint. If a `username` field is sent in the body, it is ignored.
>
> **Email is optional.** Omitting `email` (or sending `null`) keeps the existing
> email in both the local database and Keycloak. An empty or whitespace-only
> `email` is rejected with `422`.

**Success response — 200 OK**

Returns the updated `UserResponse`, including the unchanged `username` and the
current or updated `email`.

**Common errors**

| Status | Reason |
|---|---|
| `404` | user not found |
| `409` | email already registered to another user |
| `422` | validation failed |

#### Delete a user

| Item | Value |
|---|---|
| Method | `DELETE` |
| Route | `/api/admin/users/{id:guid}` |
| Authentication | Bearer + `system_administrator` |

**Path parameter**

| Parameter | Type | Required |
|---|---|---|
| `id` | GUID | yes |

**Success response — 204 No Content**

No body.

**Common errors**

| Status | Reason |
|---|---|
| `404` | user not found |

Behavior notes:

- The Keycloak user is deleted first (a `404` there is tolerated), then the
  local profile is removed.

### Role endpoints

All role endpoints require the `system_administrator` realm role. Role CRUD uses
Keycloak role IDs (GUIDs); assigning and removing roles uses the role name.

Realm roles (case-sensitive): `system_administrator`, `manager`, `staff`. The
Ansible `keycloak` role provisions `staff` and `system_administrator`; add
`manager` to `keycloak_realm_roles` if it is required.

#### Create a realm role

| Item | Value |
|---|---|
| Method | `POST` |
| Route | `/api/roles` |
| Authentication | Bearer + `system_administrator` |
| Content-Type | `application/json` |

**Request body**

```json
{
  "name": "manager",
  "description": "Can manage inventory"
}
```

| Field | Type | Required | Constraints |
|---|---|---|---|
| `name` | string | yes | 2–100 chars |
| `description` | string | no | max 500 chars |

**Success response — 201 Created**

```json
{
  "success": true,
  "message": "Role created successfully.",
  "data": {
    "id": "33333333-3333-3333-3333-333333333333",
    "name": "manager",
    "description": "Can manage inventory"
  },
  "errors": [],
  "statusCode": 201,
  "meta": null
}
```

**Common errors**

| Status | Reason |
|---|---|
| `409` | role already exists |
| `422` | `name` missing or shorter than 2 chars |

#### List all roles

| Item | Value |
|---|---|
| Method | `GET` |
| Route | `/api/roles` |
| Authentication | Bearer + `system_administrator` |

**Success response — 200 OK**

```json
{
  "success": true,
  "message": "Roles retrieved successfully.",
  "data": [
    { "id": "...", "name": "staff", "description": null },
    { "id": "...", "name": "manager", "description": null },
    { "id": "...", "name": "system_administrator", "description": null }
  ],
  "errors": [],
  "statusCode": 200,
  "meta": null
}
```

#### Get one role

| Item | Value |
|---|---|
| Method | `GET` |
| Route | `/api/roles/{id:guid}` |
| Authentication | Bearer + `system_administrator` |

**Success response — 200 OK**

Returns a single `RoleResponse`.

**Common errors**

| Status | Reason |
|---|---|
| `404` | role not found |

#### Update a role

| Item | Value |
|---|---|
| Method | `PUT` |
| Route | `/api/roles/{id:guid}` |
| Authentication | Bearer + `system_administrator` |
| Content-Type | `application/json` |

**Request body**

```json
{
  "name": "manager",
  "description": "Updated description"
}
```

**Common errors**

| Status | Reason |
|---|---|
| `404` | role not found |
| `409` | role name already exists |
| `422` | validation failed |

#### Delete a role

| Item | Value |
|---|---|
| Method | `DELETE` |
| Route | `/api/roles/{id:guid}` |
| Authentication | Bearer + `system_administrator` |

**Success response — 204 No Content**

**Common errors**

| Status | Reason |
|---|---|
| `404` | role not found |

#### Get a user's roles

| Item | Value |
|---|---|
| Method | `GET` |
| Route | `/api/users/{userId:guid}/roles` |
| Authentication | Bearer + `system_administrator` |

**Path parameter**

| Parameter | Type | Required |
|---|---|---|
| `userId` | GUID | yes |

**Success response — 200 OK**

```json
{
  "success": true,
  "message": "User roles retrieved successfully.",
  "data": ["staff"],
  "errors": [],
  "statusCode": 200,
  "meta": null
}
```

#### Assign a role to a user

| Item | Value |
|---|---|
| Method | `POST` |
| Route | `/api/users/{userId:guid}/roles/{roleName}` |
| Authentication | Bearer + `system_administrator` |

**Path parameters**

| Parameter | Type | Required |
|---|---|---|
| `userId` | GUID | yes |
| `roleName` | string | yes |

**Success response — 200 OK**

```json
{
  "success": true,
  "message": "Role assigned successfully.",
  "data": { "role": "manager" },
  "errors": [],
  "statusCode": 200,
  "meta": null
}
```

**Common errors**

| Status | Reason |
|---|---|
| `404` | user or role not found |

#### Remove a role from a user

| Item | Value |
|---|---|
| Method | `DELETE` |
| Route | `/api/users/{userId:guid}/roles/{roleName}` |
| Authentication | Bearer + `system_administrator` |

**Success response — 204 No Content**

**Common errors**

| Status | Reason |
|---|---|
| `404` | user or role not found |

## Postman setup

Create a Postman environment with these variables:

| Variable | Example value | Notes |
|---|---|---|
| `baseUrl` | `http://localhost:5080` | local `dotnet run` / Compose host port |
| `access_token` | `<from login>` | set after Login / Refresh Token |
| `refresh_token` | `<from login>` | set after Login / Refresh Token |
| `admin_user_id` | `<guid>` | existing `system_administrator` user id |
| `role_id` | `<guid>` | existing realm role id |
| `role_name` | `manager` | realm role name for assign/remove |

Construct request URLs as `{{baseUrl}}/api/auth/login`, etc.

Local Compose stack:

| Service | URL |
|---|---|
| Auth API | <http://localhost:5080> |
| Keycloak | <http://localhost:8180> |
| PostgreSQL | `localhost:5432` |

## Postman workflow and test scripts

Recommended testing sequence:

1. **Register** a user (`POST /api/auth/register`, optionally `?role=staff`).
2. **Login** (`POST /api/auth/login`). The response returns `data.accessToken`
   and `data.refreshToken`.
3. **Save tokens** in Postman environment variables using the test script below.
4. **Get current user** (`GET /api/auth/me`) with `Authorization: Bearer {{access_token}}`.
5. **Change password** (`PUT /api/password/change`) with the Bearer header.
6. **Refresh token** (`POST /api/auth/refresh-token`) with the refresh token body.
7. **Logout** (`POST /api/auth/logout`) with the Bearer header and refresh token
   body.
8. **Admin / role endpoints** — only with a token belonging to a user that has
   the `system_administrator` realm role. Public registration always assigns
   `staff` only, so create the first administrator manually in Keycloak.

### Postman test scripts

**Login / Refresh Token — save tokens automatically**

Add this to the **Tests** tab of the Login or Refresh Token request:

```javascript
if (pm.response.code === 200) {
  const body = pm.response.json();
  if (body.data && body.data.accessToken) {
    pm.environment.set("access_token", body.data.accessToken);
  }
  if (body.data && body.data.refreshToken) {
    pm.environment.set("refresh_token", body.data.refreshToken);
  }
}
```

**Logout — clear tokens**

Add this to the **Tests** tab of the Logout request:

```javascript
if (pm.response.code === 204) {
  pm.environment.unset("access_token");
  pm.environment.unset("refresh_token");
}
```

## Configuration

Everything is read from configuration/environment variables. Keycloak client
secrets are never committed.

| Setting | Environment variable | Notes |
|---|---|---|
| `ConnectionStrings:AuthDb` | `ConnectionStrings__AuthDb` | required |
| `Keycloak:BaseUrl` | `Keycloak__BaseUrl` | required; `appsettings.json` uses `http://keycloak:8080` for containers, `appsettings.Development.json` overrides it with `http://localhost:8180` for local runs |
| `Keycloak:Realm` | `Keycloak__Realm` | required; `inventory-realm` in `appsettings.json` |
| `Keycloak:ClientId` | `Keycloak__ClientId` | required; `inventory-client` in `appsettings.json` |
| `Keycloak:ClientSecret` | `Keycloak__ClientSecret` | required; generated by Keycloak, synced to the untracked `.env` by Ansible; never committed |
| `Keycloak:AdminClientId` | `Keycloak__AdminClientId` | required; `inventory-admin-client` in `appsettings.json` |
| `Keycloak:AdminClientSecret` | `Keycloak__AdminClientSecret` | required; generated by Keycloak, synced to the untracked `.env` by Ansible; never committed |
| `Keycloak:Audience` | `Keycloak__Audience` | required; must match the `aud` claim of real access tokens |
| `Keycloak:Issuer` | `Keycloak__Issuer` | optional issuer override |
| `Keycloak:AdminTokenRefreshMarginSeconds` | `Keycloak__AdminTokenRefreshMarginSeconds` | default `30` |

Non-secret values live in `appsettings.json`; secrets come from environment
variables or user secrets. The options are validated on startup: the service
refuses to start when a required value is missing and names the exact key.

`Keycloak:Issuer` matters when the URL that mints tokens differs from the URL
this service calls. Locally both are `http://localhost:8180`, so it can stay
empty. In Docker the API calls `http://keycloak:8080` while tokens carry the
public issuer. `docker-compose.yml` sets:

```text
Keycloak__Issuer=${KEYCLOAK_PUBLIC_URL}/realms/${KEYCLOAK_REALM}
```

`docker-compose.yml` currently sets `KC_HOSTNAME` to the public URL
(`http://localhost:${KEYCLOAK_HOST_PORT}`). It does not set
`KC_HOSTNAME_BACKCHANNEL_DYNAMIC`, health, or metrics flags.

### Audience

Audience validation is always enabled. `Keycloak:Audience` (or
`Keycloak__Audience` / `KEYCLOAK_AUDIENCE`) must contain the audience that the
real access tokens carry in their `aud` claim. `appsettings.json` ships with the
value `inventory-app` (matching the `inventory-app` audience mapper attached to
the `Inventory Client` client), so it matches real access tokens before logging
in through this API.

To find the correct value, log in once and decode the access token
(for example at <https://jwt.io>), then read `aud`. Use exactly that value.
Do not add a Keycloak audience mapper for this service; the configured value
must simply match what Keycloak already issues.

## Keycloak provisioning

The realm, clients, and roles are provisioned by the Ansible `keycloak` role
(`ansible/playbooks/keycloak.yml`). Do not recreate them by hand.

- Realm: `inventory-realm`.
- Regular client: `inventory-client`, confidential, Direct Access Grants on.
- Admin API client: `inventory-admin-client`, confidential, service accounts on,
  with the `realm-management` roles `view-users`, `manage-users`, `view-realm`,
  and `manage-realm`.
- Ansible provisioning authenticates as `admin-cli` in the `master` realm. That
  client is never used by this service at runtime.

`appsettings.json` holds the realm and both client IDs. The client secrets are
generated by Keycloak. The Ansible role reads the generated secrets and writes
them, with the client IDs, to the untracked `.env` that Docker Compose reads.
Never commit the secrets or put them in `appsettings.json`.

For local `dotnet run`, store the two secrets outside the repository with user
secrets:

```bash
dotnet user-secrets set "Keycloak:ClientSecret" "<value>"
dotnet user-secrets set "Keycloak:AdminClientSecret" "<value>"
```

For containers, let Compose pass the `.env` values; do not bake secrets into the
image. Rerunning the Ansible playbook resyncs `.env` from the existing Keycloak
secrets; it does not rotate them.

Create the first administrator manually in Keycloak: set a password and assign
`system_administrator`. Public registration always gets the `staff` role only.
Roles are intentionally **not** recreated on service startup. If you delete a
role in Keycloak, it stays deleted after a restart.

## Run with Docker Compose

From the repository root:

```bash
cp .env.example .env        # then edit every value
docker compose up -d --build
```

| Service | URL |
|---|---|
| Auth API | <http://localhost:5080> |
| Keycloak | <http://localhost:8180> |
| PostgreSQL | `localhost:5432` |

`.env.example` documents host ports (`POSTGRES_HOST_PORT`, `KEYCLOAK_HOST_PORT`,
`AUTH_SERVICE_HOST_PORT`, plus pending-service ports), database names
(`AUTH_DB_NAME`, `KEYCLOAK_DB_NAME`, `PRODUCT_DB_NAME`, `INVENTORY_DB_NAME`),
the per-service database roles (`AUTH_DB_USER`/`AUTH_DB_PASSWORD`, ...), Keycloak
URLs, realm/client IDs, audience, and application secrets. Compose reads these
from `.env`; keep the two files in sync.

`KEYCLOAK_INTERNAL_URL` and `KEYCLOAK_MANAGEMENT_HOST_PORT` exist in
`.env.example` but are not currently consumed by `docker-compose.yml`. Auth
Service gets its internal Keycloak URL from `appsettings.json`
(`http://keycloak:8080`) and its local URL from
`appsettings.Development.json` (`http://localhost:8180`). `Keycloak__BaseUrl`
can override either value.

`KEYCLOAK_AUDIENCE` ships with the value
`inventory-app`; replace it with the real `aud` claim from
an issued access token before using protected endpoints.

This repository does not create databases or roles. `auth_db` and the
`auth_service` login role must already exist before the service starts;
provisioning is expected to be handled by deployment tooling (planned: Ansible)
outside this repository. Compose uses the `*_DB_NAME`, `*_DB_USER`, and
`*_DB_PASSWORD` values from `.env` to build the connection string, so they must
match what the external provisioning created. Each role can connect only to its
own database. See
[`documentation/database-operations.md`](../../../documentation/database-operations.md)
for details.

The default stack starts PostgreSQL and Keycloak. This service, Product,
Inventory, and Procurement are declared behind the optional `pending` profile
because they cannot run yet (missing Dockerfiles or an unfinished
implementation).

The API does not create its tables on startup. Run the migration command in the
[Migrations](#migrations) section once after PostgreSQL is up, otherwise the API
starts but every user endpoint fails. There are no Compose healthchecks at this
stage: this service starts after the Keycloak container starts, not after
Keycloak is fully ready, so it must tolerate Keycloak still initializing.

## Migrations

EF Core migrations are applied **manually**; the application never touches the
schema at startup. The EF tools load the normal application configuration, so
`ConnectionStrings:AuthDb` must be available through an environment variable or
user secrets. No placeholder connection string exists in the code.

```bash
cd backend/services/KeycloakAuthService

export ConnectionStrings__AuthDb="Host=localhost;Port=5432;Database=auth_db;Username=auth_service;Password=<AUTH_DB_PASSWORD>"

dotnet ef database update \
  --project KeycloakAuthService.Infrastructure \
  --startup-project KeycloakAuthService.API
```

To create a new migration:

```bash
dotnet ef migrations add <MigrationName> \
  --project KeycloakAuthService.Infrastructure \
  --startup-project KeycloakAuthService.API \
  --output-dir Persistence/Migrations
```

## Run locally without Docker

1. Start PostgreSQL and Keycloak (`docker compose up -d postgres keycloak`).
2. Store the connection string and secrets in user secrets:

```bash
cd backend/services/KeycloakAuthService/KeycloakAuthService.API
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:AuthDb" "Host=localhost;Port=5432;Database=auth_db;Username=auth_service;Password=..."
dotnet user-secrets set "Keycloak:ClientSecret" "..."
dotnet user-secrets set "Keycloak:AdminClientSecret" "..."
```

`Keycloak:BaseUrl` comes from `appsettings.Development.json`
(`http://localhost:8180`) when running with the Development environment, so the
Keycloak container must be published on port `8180` (Compose does this).
`Keycloak:Issuer` is not needed locally: it falls back to the same public URL.

3. Apply the migrations (see [Migrations](#migrations)).
4. Run it:

```bash
dotnet run
```

The API listens on <http://localhost:5080>.

## Build and test

```bash
cd backend/services/KeycloakAuthService

dotnet build KeycloakAuthService.slnx
dotnet test KeycloakAuthService.slnx
```

Tests use xUnit and FakeItEasy. Unit tests fake `IKeycloakService` and
`IUserRepository`. Integration tests use `WebApplicationFactory` with an
in-memory database, a fake Keycloak client and a test authentication scheme.
No real Keycloak or Docker is required.

The test authentication scheme reads two headers, which is only available inside
the test host:

```text
X-Test-User: <keycloak user id>
X-Test-Roles: staff,system_administrator
```

## Design notes and limitations

- **Direct Access Grant is temporary.** Login and current-password verification
  use the Resource Owner Password Credentials flow for development and Postman
  testing. It fails when the realm requires MFA, conditional OTP, consent or a
  custom authentication flow. The intended browser flow is Authorization Code
  with PKCE, which is not implemented yet. This service is not a BFF and does
  not use cookie-based sessions.
- **Logout does not revoke access tokens.** Logout revokes the refresh token in
  Keycloak. An already-issued access token generally remains valid until its
  expiration unless an additional revocation strategy is implemented.
- **API Gateway postponed.** Product, Inventory, and Procurement do not validate
  JWTs and must not be exposed publicly. The future Gateway is expected to
  validate signature/issuer/audience/expiry and pass trusted identity context
  downstream.
- **Admin token caching.** The service-account token is cached in memory and
  renewed shortly before expiry. A lock prevents duplicate token requests. No
  Redis is involved; running multiple replicas means one token per replica.
- **Compensation, not distributed transactions.** If role assignment or saving
  the local user fails after the Keycloak user was created, the service tries to
  delete that Keycloak user. If the cleanup itself fails, the failure is logged
  and the Keycloak user must be removed manually.
- **No local authorization data.** Roles are read from Keycloak on demand, so
  every role change is immediately reflected. This costs one Keycloak call per
  `/api/auth/me` request.
- **Manual migrations.** The API never applies migrations at startup. Every
  deployment runs `dotnet ef database update` as its own step before starting the
  service.
- **PostgreSQL credentials.** The local Compose file uses one PostgreSQL server
  with one database per service. Each service has its own login role and can
  connect only to its own database; the `postgres` admin account is used only
  for manual administration and backups. Databases and roles are provisioned
  outside this repository (planned: Ansible). Services read their own
  connection string from `.env`, so the database names, roles, and passwords
  there must match the external provisioning. Use Kubernetes Secrets for
  deployments.
- **Keycloak hostname.** Compose sets `KC_HOSTNAME` to the public URL
  (`http://localhost:${KEYCLOAK_HOST_PORT}`). Tokens therefore carry the public
  issuer, while containers reach Keycloak at `http://keycloak:8080` through
  `Keycloak:BaseUrl`. Compose does not currently set
  `KC_HOSTNAME_BACKCHANNEL_DYNAMIC`, health, or metrics flags.
- **First and last name** are stored only in `AuthDB`. Keycloak user profile
  settings are managed separately and are not modified by this service.
- **Keycloak client provisioning.** The service uses `inventory-client` for user
  authentication and `inventory-admin-client` for Admin API operations. Both are
  provisioned by the Ansible `keycloak` role; `inventory-client` has Direct
  Access Grants enabled and `inventory-admin-client` uses a service account. The
  Ansible role also keeps the generated client secrets in the untracked `.env`.
