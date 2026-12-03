# BloodBank Connect – Donor & Request Matching

An end-to-end ASP.NET Core 8 solution that matches hospital blood requests with available inventory (FEFO) and eligible nearby donors, built across Milestones 1–3.

---

## Architecture Diagram

```mermaid
flowchart TB
    User["Browser / Postman / Thunder Client"] --> APIM["Azure API Management (APIM)"]
    User --> Web["BloodBankConnect.Web (ASP.NET Core MVC :5110)"]
    Web --> Ocelot["Ocelot API Gateway (:5200)"]
    APIM --> Ocelot

    Ocelot -->|/gateway/auth, /donors, /camps| DonorApi["DonorService.Api (:5201)"]
    Ocelot -->|/gateway/inventory| InvApi["InventoryService.Api (:5202)"]
    Ocelot -->|/gateway/requests| ReqApi["RequestService.Api (:5203)"]

    DonorApi --> DonorDb[("BloodBank_DonorDb (SQL Server)")]
    InvApi --> InvDb[("BloodBank_InventoryDb (SQL Server)")]
    ReqApi --> ReqDb[("BloodBank_RequestDb (SQL Server)")]

    InvApi <--> Redis["Azure Cache for Redis (Stock Summary)"]
    ReqApi -->|FEFO Allocation| InvApi
    ReqApi -->|UrgentRequest Event| SB["Azure Service Bus (urgent-requests)"]
    SB --> DonorApi

    TimerFn["Azure Timer Function (Near-Expiry Flag)"] --> Ocelot
    EG["Azure Event Grid + Durable Function"] --> Ocelot

    subgraph CloudGovernance["Milestone 3: Secrets, Config & CI/CD"]
        MI["Managed Identity (DefaultAzureCredential)"] --> KV["Azure Key Vault (DBs, JWT, Service Bus, Sms:ApiKey)"]
        MI --> AC["Azure App Configuration (Shared Settings + SmsAlerts Flag)"]
        GHA["GitHub Actions: Build -> Test -> ACR Push -> Dev -> Approval -> Prod"] --> ACR["Azure Container Registry"]
    end

    DonorApi -.-> MI
    InvApi -.-> MI
    ReqApi -.-> MI
    Ocelot -.-> MI
    Web -.-> MI
```

---

## Repository Structure

```text
BloodBankConnect.sln
├── .github/
│   ├── CODEOWNERS
│   ├── pull_request_template.md
│   └── workflows/ci-cd.yml                 # M3: Build -> Test -> ACR -> Dev -> Approval -> Prod
├── deploy/
│   ├── apim-policy.xml                     # M2: APIM rate-limit & security headers policy
│   ├── azure-m2-deploy.ps1                 # M2: ACR, Service Bus, Redis, App Service, APIM
│   ├── azure-m3-deploy.ps1                 # M3: Key Vault, Managed Identity, App Config, SmsAlerts flag
│   └── setup-github-branch-protection.ps1  # M3: Branch protection on main
├── docs/
│   └── BloodBankConnect_M2.postman_collection.json
├── SqlScripts/
│   └── 01_BloodBankConnect_Schema.sql      # M1: Tables, Indexes, View, Stored Proc, Trigger
├── src/
│   ├── BloodBankConnect.Contracts/         # Shared DTOs, Events, Security & Cloud Config Extensions
│   ├── BloodBankConnect.Web/               # M1 MVC UI + M2 Gateway HttpClient Consumer
│   ├── BloodBankConnect.DonorService.Api/  # Donors, Camps, JWT Auth, Service Bus Consumer, SMS Alerts
│   ├── BloodBankConnect.InventoryService.Api/ # Blood Units, Stock Summary, Redis Cache, FEFO
│   ├── BloodBankConnect.RequestService.Api/   # Hospitals, Requests, Service Bus Publisher
│   ├── BloodBankConnect.Gateway/           # Ocelot API Gateway
│   └── BloodBankConnect.Functions/         # Timer (Near-Expiry) + Event Grid / Durable Orchestrator
└── tests/
    └── BloodBankConnect.Tests/             # xUnit + Moq service-layer & cloud tests
```

---

## Prerequisites

- **.NET 8 SDK** (`8.0.x`)
- **SQL Server** (local `localhost\SQLEXPRESS`, Docker SQL Server, or Azure SQL)
- *(Optional)* **Docker Desktop**, **Azure CLI (`az`)**, **GitHub CLI (`gh`)**, **Azure Functions Core Tools (`func`)**

---

## Running Locally

### 1. Run Unit Tests
```powershell
dotnet test tests/BloodBankConnect.Tests/BloodBankConnect.Tests.csproj -c Release --verbosity normal
```

### 2. Run Microservices Mode (M2 + M3)
Ensure SQL Server is running on `localhost\SQLEXPRESS`, then start the 5 apps in separate terminals:
```powershell
dotnet run --project src/BloodBankConnect.DonorService.Api/BloodBankConnect.DonorService.Api.csproj
dotnet run --project src/BloodBankConnect.InventoryService.Api/BloodBankConnect.InventoryService.Api.csproj
dotnet run --project src/BloodBankConnect.RequestService.Api/BloodBankConnect.RequestService.Api.csproj
dotnet run --project src/BloodBankConnect.Gateway/BloodBankConnect.Gateway.csproj
dotnet run --project src/BloodBankConnect.Web/BloodBankConnect.Web.csproj
```
- **Web App:** `http://localhost:5110`
- **Ocelot Gateway:** `http://localhost:5200`
- **Swagger UIs:** `5201/swagger`, `5202/swagger`, `5203/swagger`

### 3. Run Standalone M1 Monolith Mode
Set `"UseGateway": false` in `src/BloodBankConnect.Web/appsettings.json`, then run:
```powershell
dotnet ef database update --project src/BloodBankConnect.Web/BloodBankConnect.Web.csproj
dotnet run --project src/BloodBankConnect.Web/BloodBankConnect.Web.csproj
```

### 4. Run with Docker Compose
```powershell
Copy-Item .env.example .env
# Edit .env with strong SQL_SA_PASSWORD and JWT_SIGNING_KEY
docker compose up --build
```

### Seeded Role Accounts & Local Secrets
Set `Jwt:SigningKey` (32+ chars) and optional local seed passwords via `dotnet user-secrets` or environment variables (never commit secrets to Git):
```powershell
$env:Jwt__SigningKey = "<SET_32_CHAR_JWT_SIGNING_KEY>"
$env:SeedUsers__AdminPassword = "<SET_LOCAL_ADMIN_PASSWORD>"
$env:SeedUsers__HospitalPassword = "<SET_LOCAL_HOSPITAL_PASSWORD>"
$env:SeedUsers__DonorPassword = "<SET_LOCAL_DONOR_PASSWORD>"
```
Seeded account emails:
- **Admin:** `admin@bloodbankconnect.local`
- **Hospital:** `citygeneral@bloodbankconnect.local`
- **Donor:** `aarav.sharma@bloodbankconnect.local`

---

## Milestone 3: CI/CD, Key Vault & Feature Flags

1. **GitHub Branch Protection:** Push to a GitHub repository on `main`, create feature branches (`feature/...`), and run `deploy/setup-github-branch-protection.ps1` (requires 1 PR approval + passing `Build Solution` and `Run xUnit Tests` checks).
2. **GitHub Actions Pipeline (`.github/workflows/ci-cd.yml`):**
   - Runs `build` → `test` → `docker-build-push` (ACR) → `deploy-dev` → manual approval gate (`production` environment) → `deploy-prod`.
   - Configure GitHub Environment `production` with **Required reviewers** in **Settings → Environments**.
3. **Azure Key Vault + Managed Identity + App Configuration:**
   - Run `deploy/azure-m3-deploy.ps1` to store `ConnectionStrings--DonorDb`, `ConnectionStrings--InventoryDb`, `ConnectionStrings--RequestDb`, `ConnectionStrings--Redis`, `ServiceBus--ConnectionString`, `Jwt--SigningKey`, and `Sms--ApiKey` in **Azure Key Vault**.
   - Enables System-Assigned **Managed Identity** with `Key Vault Secrets User` and `App Configuration Data Reader` roles.
   - Configures shared settings (`Jwt:Issuer`, `Jwt:Audience`, `BloodBank:NearExpiryDays`) and the **`SmsAlerts`** feature flag in **Azure App Configuration**.
   - Inspect live SMS feature status via `GET /gateway/donors/sms-feature-status`.
