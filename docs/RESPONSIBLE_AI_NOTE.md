# Responsible AI Note – BloodBank Connect Agent

## 1. Data the Agent Can Access (Data Minimization)
The BloodBank Connect RAG & Microsoft Foundry Agent operates under strict least-privilege access:
- **Accessible Data:**
  - **Eligible Donor Availability:** `DonorId`, `FullName`, `BloodGroupCode`, `City`, `Age`, `LastDonationDate`, and `Phone` (strictly for eligible donors returned by `find_eligible_donors`).
  - **Aggregated Blood Inventory:** Non-personal unit counts (`AvailableUnits`, `AllocatedUnits`, `ExpiringSoonUnits`, `ExpiredUnits`) per blood group via `get_blood_stock_summary`.
  - **Internal Documentation:** Grounded policy, storage/FEFO manual, and FAQ markdown files in `docs/knowledge-base/`.
- **Explicitly Excluded / Redacted Data:**
  - Never accesses `UserAccounts`, `PasswordHash`, `Jwt:SigningKey`, `Sms:ApiKey`, database connection strings, or Service Bus credentials.
  - Personal `Email` and `DateOfBirth` fields are stripped by `BloodBankMcpService.FindEligibleDonorsAsync` before returning donor results to the LLM/agent context.

---

## 2. Actions Requiring Explicit User Confirmation
To prevent unintended clinical, inventory, or communication side effects, all actions are classified into **Read-Only** vs. **Confirmation-Gated**:

| Action / MCP Tool | Category | User Confirmation Required? | Behavior |
|---|---|---|---|
| `find_eligible_donors` | Read-Only Search | No | Queries eligible donors by blood group & city |
| `get_blood_stock_summary` | Read-Only Search | No | Reads stock counts by blood group |
| `search_policy_knowledge` | Read-Only RAG | No | Retrieves cited policy/manual/FAQ sections |
| `create_urgent_blood_request` | **State-Changing / Alerting** | **Yes (`confirmed = true`)** | If unconfirmed, pauses and returns a preview (`409` / `RequiresConfirmation = true`) for human approval before posting to `RequestService.Api` (which triggers Service Bus / SMS alerts) |
| Request Fulfilment / Inventory Mutation | **Clinical Allocation** | **Yes (Admin UI/API)** | Not exposed as an autonomous agent write tool; requires authenticated `Admin` confirmation |
