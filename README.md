# VeraFlag

A multi-tenant feature flag and encrypted secrets management Web API built with **C# / .NET 10**, **ASP.NET Core**, **Entity Framework Core**, and **PostgreSQL**.

> **Note:** VeraFlag is a backend-only API project built to explore multi-tenant data isolation, application-layer secret encryption, and automated audit logging in .NET 10.

---

## Key Features

- **Multi-Tenant Architecture:** Isolates tenants, users, projects, environments, feature flags, and secrets at the schema and query layers in PostgreSQL.
- **Encrypted Secret Storage (AES-256-GCM):** Encrypts environment secrets at rest using authenticated encryption (`AesGcm`) with base64 and payload-size validation before decryption.
- **Authentication & Authorization:** Supports JWT authentication, cookie-based auth, Role-Based Access Control (RBAC), and scoped API keys for programmatic access.
- **Automated Audit Logging:** Captures create, update, and delete events automatically via custom EF Core interceptors rather than scattering manual logging across controllers.
- **Operational Readiness:** Includes OpenAPI/Swagger documentation with auth support, `/health` and `/ping` liveness endpoints, xUnit test coverage, and GitHub Actions CI.

---

## Tech Stack

- **Runtime & Framework:** .NET 10, C#, ASP.NET Core Web API
- **Data & ORM:** PostgreSQL, Entity Framework Core (with custom `SaveChanges` interceptors)
- **Security:** AES-256-GCM (`System.Security.Cryptography.AesGcm`), JWT Bearer & Cookie Auth, RBAC
- **Documentation & Testing:** OpenAPI / Swagger, xUnit, GitHub Actions CI

---

## Domain Overview

The API models configuration hierarchically under each tenant:

~~~text
Tenant
 ├── Users (RBAC roles)
 ├── ApiKeys
 ├── AuditLogs (populated automatically via EF Core interceptors)
 └── Projects
      └── Environments (e.g., Development, Staging, Production)
           ├── Feature Flags
           └── Encrypted Secrets (AES-256-GCM)
~~~

---

## API Surface

| Area | Responsibility |
| --- | --- |
| **Tenants & Users** | Tenant management, user provisioning, and role-based access |
| **Projects & Environments** | Organizing applications and isolated deployment stages |
| **Feature Flags** | CRUD operations and toggling per project environment |
| **Secrets** | Encrypted secret storage, retrieval, and rotation per environment |
| **API Keys** | Generating and revoking scoped keys for service-to-service access |
| **Audit** | Read-only audit trail of configuration and secret changes |
| **Health** | `/health` and `/ping` endpoints for uptime checks |

Full interactive endpoint documentation is available via Swagger UI when running in development mode.

---

## Getting Started

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/)
- [PostgreSQL](https://www.postgresql.org/) (local instance or Docker container)

### 1. Clone the repository

~~~bash
git clone https://github.com/AJRogers78/VeraFlag.git
cd VeraFlag
~~~

### 2. Configure local secrets

Use `dotnet user-secrets` (recommended) or `appsettings.Development.json` inside `VeraFlag.WebApi` to provide your local PostgreSQL connection string, JWT signing key, and AES-256 encryption key:

~~~bash
cd VeraFlag.WebApi
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=veraflag;Username=postgres;Password=your_password"
dotnet user-secrets set "Encryption:MasterKey" "<your-base64-32-byte-key>"
dotnet user-secrets set "Jwt:Key" "<your-jwt-signing-key>"
~~~

### 3. Apply database migrations

~~~bash
dotnet ef database update
~~~

### 4. Run the API

~~~bash
dotnet run
~~~

Once running, open the Swagger UI URL printed in the console (typically `https://localhost:<port>/swagger`) to explore and test the endpoints.

### 5. Run the test suite

From the repository root:

~~~bash
dotnet test
~~~
