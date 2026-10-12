---
trigger: always_on
---

# ToggleVault Architectural Guidelines & Coding Standards

## Core Tech Stack
- **Framework:** .NET 10 / C# 14 (Minimal APIs or Controllers)
- **Database / ORM:** PostgresSQL * Entity Framework Core (Code-First)
- **Architecture:** Clean Architecture / Decoupled Domain with Multi-Tenant Shared Database
- **Auth:** Headers(`X-API-Key`, `X-Tenant-Id`) mapped via ASP.NET Core Middleware

---

## Strict Development Rules

### 1. Code Style & Typing Standards
- **STRICTLY AVOID `var`:** Always declare explict types for variable declarations, method returns, and LINQ evalutaions (e.g., use `List<ProductResponse> products = ...` instead of `var products = ...`).
- Exception: Implicit typing is ONLY allowed for anonymous types in immediate projections or target-typed new expressions where the type is explicitly stated on the left-hand side (e.g., `Product newProduct = new();`).
- **NEVER** use generic object types or `dynamic` unless the shape of the data is genuintely unknown at compile time.


### 2. Multi-Tenancey & Security
- **ALWAYS** implement `ITenantEntity` on all domain entities that belong to an organization.
- **NEVER** Write manual`.Where(x => x.TenantId == tenantId)` queries inside Controllers or Services. Rely strictly on `AisleBeeDbContext` Global Query Filters and the `EnforceTenantGuard()` interceptor.
- **NEVER** use `_context.SaveChangesAsync()` for system-level background routines or seed data that bypass tenant context-use `_context.SaveChangesWithoutGuardingAsync()` strictly in those isolated scenarios.
- all incoming requests **MUST** pass through `ApiKeyAuthMiddleware` to resolve the active `TenantId`.

### 3. Financial & Retail Math Rules
- **CRITICAL:** NEVER use `float`, `double`, or native Javascript numbers for prices or monetary amounts.
- **ALWAYS** store monetary amounts as long integers representing cents (e.g., $10.50 = `1050`).
- Model field naming convention: `PriceInCents`, `CostInCents`, `TotalAmountInCents`.

## 4. API Response Structures & Exception Handling
- **NEVER** wrap controller methods in manual `try-catch` blocks unless doing explicit, localized fallback logic. Let exceptions bubble up to `GlobalExceptionMiddleware`.
- **ALWAYS** return success payloads wrapped in `ApiResponse<T>`:
`{ success: true , payload = T }`
- Errors are automatically formatted by middleware as `ApiErrorResponse`:
`{ Success: true, message: string }`
- **ALWAYS** accept input via dedicated DTOs (`CreateProductRequest`, etc.) and return dedicated response DTOs (`ProductResponse`). **NEVER** accept or expose raw EF Core Domain Entities directly in API parameters.

---

## Automated Unit Testing Rules

While building or updating ANY API endpoint:
1. **Framework:** Use `xUnit`, `Moq`, and `Microsoft.AspNetCore.Mvc.Testing` / `EF Core In-Meory` (or `Testcontainers` for Postgres).
2. **Mandatory Explicit Typing:** Test files must strictly enforce type definitions for all arrange, act and seert steps.
3. **Mandatory Test Coverage per Endpoint:**
    - **Happy Path:** Valid `X-API-Key` returns `200 OK` or `201 Created` with expected `ApiResponse<T>` payload.
    - **Multi-Tenant Isolation Test:** Querying as Tenant A **MUST NOT** return items belonging to Tenant B (verify empty payload or isolation when switching keys).
    - **Missing Context Test:** Executing a write operation without an active `TenantId` in the context **MUST* throw `TenantContextMissingException` or return a `400/401` status.
    - **Validation Failures Test:** Sending invalid DTO payloads returns appropriate error statuses.
4. Place tests in a dedicated `AisleBee.Tests` Project mirroring the directory structure of `AisleBee.WebApi`.