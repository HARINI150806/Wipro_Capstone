# GitHub Copilot Usage Evidence – BloodBank Connect

This document summarizes how **GitHub Copilot** and **Copilot Chat** were applied across the four required development categories in `BloodBank Connect`.

---

## 1. Generated Unit Tests
- **Target:** `tests/BloodBankConnect.Tests/` (`DonorServiceTests.cs`, `InventoryServiceTests.cs`, `RequestServiceTests.cs`, `SmsFeatureFlagM3Tests.cs`, `AgenticAiM4Tests.cs`)
- **How Copilot Assisted:** Generated Arrange-Act-Assert xUnit + `Moq` test cases covering boundary conditions:
  - Donor `IValidatableObject` age bounds (`< 18` / `> 65`) and `90-day` donation cooldown enforcement.
  - FEFO allocation ordering (`ExpiryDate ASC`), partial fulfilment (`PartiallyFulfilled`), and `InsufficientStockException`.
  - Feature flag gating (`SmsAlerts` enabled/disabled + Key Vault `Sms:ApiKey` missing).
  - MCP tool confirmation gating (`confirmed=false` returns `RequiresConfirmation = true`) and RAG citation retrieval.

## 2. Refactoring
- **Target:** `src/BloodBankConnect.Contracts/Cloud/CloudConfigurationExtensions.cs` & `src/BloodBankConnect.Contracts/Security/SecurityExtensions.cs`
- **Before:** Each of the 5 ASP.NET Core apps (`DonorService.Api`, `InventoryService.Api`, `RequestService.Api`, `Gateway`, `Web`) duplicated security headers, JWT validation reading, and Azure Key Vault / App Configuration setup.
- **After:** Refactored into reusable extension methods (`AddBloodBankCloudConfigAndSecrets()`, `UseBloodBankAppConfiguration()`, `UseSecurityHeaders()`, `JwtConfigurationHelper.ReadJwtSettings()`), eliminating cross-service boilerplate while ensuring consistent Managed Identity and security behavior.

## 3. Documentation
- **Targets:**
  - `README.md` (complete system Mermaid architecture diagram, solution layout, and local/Docker/Azure runbooks).
  - `docs/knowledge-base/*.md` (domain policy, FEFO storage manual, and FAQ markdown documents grounding the RAG agent).
  - `docs/RESPONSIBLE_AI_NOTE.md` and XML doc comments (`/// <summary>`) across domain entities, services, filters, Tag Helpers, and MCP tools.

## 4. Copilot Chat Debugging
Key real-world bugs diagnosed and resolved with Copilot Chat during implementation:
1. **EF Core Idempotent SQL Script Batch Error:** `CREATE OR ALTER VIEW/PROCEDURE/TRIGGER` cannot sit directly inside `IF NOT EXISTS (...) BEGIN ... END` in T-SQL. Wrapped DDL statements inside `EXEC(N'...')` in `20261203095955_AddSqlObjects.cs` so `01_BloodBankConnect_Schema.sql` executes cleanly.
2. **Ocelot `/health` 404 Pipeline Ordering:** `app.MapGet("/health", ...)` ran after `await app.UseOcelot()` and returned `404`. Moved `/health` to `app.Map("/health", ...)` before `UseOcelot()` in `BloodBankConnect.Gateway/Program.cs`.
3. **JWT Persistence Across Session Restarts:** `GatewayBearerTokenHandler` originally read `JwtToken` only from in-memory `Session`, causing `401 Unauthorized` after MVC restarts while the Auth Cookie remained valid. Added encrypted Cookie Claim fallback in `AccountController.cs` and `GatewayApiClients.cs`.
4. **C# Namespace Collision in xUnit Project:** Referencing `BloodBankConnect.RequestService.Api` caused `RequestService` in `RequestServiceTests.cs` to resolve as a namespace; resolved via type aliases (`using RequestSvc = ...`).

> *Submission Note:* Attach screenshots of your VS Code / GitHub Copilot Chat sessions alongside this log if required by your evaluator.
