[![CI / Test Suite](https://github.com/AJRogers78/VeraFlag/actions/workflows/dotnet.yml/badge.svg?branch=main)](https://github.com/AJRogers78/VeraFlag/actions/workflows/dotnet.yml)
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

```text
Tenant
 ├── Users (RBAC roles)
 ├── ApiKeys
 ├── AuditLogs (populated automatically via EF Core interceptors)
 └── Projects
      └── Environments (e.g., Development, Staging, Production)
           ├── Feature Flags
           └── Encrypted Secrets (AES-256-GCM)
