# BloodBank Connect – Blood Storage & FEFO Operations Manual

## 1. Collection Volume & Shelf Life Standards
- Standard whole-blood collection unit volume must be between **250 ml and 500 ml** (default **450 ml**), enforced by `[ValidUnitVolume(250, 500)]`.
- Whole blood units are stored at **2°C to 6°C** and have a standard **35-day shelf life** from `CollectionDate` to `ExpiryDate`.

## 2. First-Expiry-First-Out (FEFO) Fulfilment Policy
- All hospital blood request allocations must follow **FEFO (First-Expiry-First-Out)** ordering so non-expired units closest to expiry are issued first, minimizing wastage.
- Units whose `ExpiryDate` is earlier than today are excluded from allocation and marked `Expired`.
- If fewer units are available than `UnitsRequired`, the request transitions to `PartiallyFulfilled` until remaining units are allocated.

## 3. Near-Expiry Monitoring (Timer Azure Function)
- `FlagNearExpiryUnitsFunction` runs daily at **02:00 UTC** (`0 0 2 * * *`) to scan inventory.
- Available units expiring within **7 days** (configurable via shared Azure App Configuration setting `BloodBank:NearExpiryDays`) are flagged as **nearing expiry**.
- Units past `ExpiryDate` are transitioned to `BloodUnitStatus.Expired`, invalidating the Redis `stock-summary` cache immediately.

## 4. Urgent & Critical Request Escalation
- Requests with `UrgencyLevel` set to `Urgent` or `Critical` publish an `UrgentRequest` integration event to **Azure Service Bus** (`urgent-requests`).
- `DonorService` and the Durable Functions orchestrator match eligible donors in the target city and blood group.
