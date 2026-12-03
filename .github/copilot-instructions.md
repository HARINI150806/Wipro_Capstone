# GitHub Copilot Instructions – BloodBank Connect

- Follow ASP.NET Core 8 Clean Architecture: Controllers → Services → Repositories → EF Core / SQL Server.
- Never hardcode connection strings, JWT signing keys, Service Bus keys, or SMS API keys; load via `IConfiguration`, `dotnet user-secrets`, or Azure Key Vault (`DefaultAzureCredential`).
- Enforce `IValidatableObject` donor eligibility (age 18–65, 90-day cooldown) and FEFO (First-Expiry-First-Out) blood unit allocation.
- Add xUnit + Moq unit tests in `tests/BloodBankConnect.Tests/` for every new service or agent tool.
