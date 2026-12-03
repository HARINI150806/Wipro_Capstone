# BloodBank Connect – Donor Eligibility & Registration Policy

## 1. Age Eligibility Criteria
- Registered blood donors must be between **18 and 65 years of age** at the time of registration and donation.
- Age is computed dynamically from `DateOfBirth` and enforced both in the MVC/API models via `IValidatableObject` and in the `DonorService` domain rules.

## 2. 90-Day Donation Cooldown Rule
- A minimum interval of **90 days** is mandatory between consecutive whole-blood donations.
- If a donor's `LastDonationDate` is within the past 90 days, the donor is automatically placed in **cooldown (`IsEligible = false`)** until 90 days have elapsed.
- When a new `BloodUnit` is recorded in Milestone 1, SQL trigger `trg_BloodUnit_AfterInsert_UpdateDonor` updates `LastDonationDate` and cooldown status automatically.

## 3. Donation Camp Registration Rules
- Donors may register for scheduled donation camps (`DonationCamps`) across cities.
- Duplicate registrations for the same donor and camp are blocked via unique index `(DonorId, CampId)`.
- Donors in cooldown or marked ineligible cannot register for upcoming camps whose `CampDate` falls within the 90-day cooldown window.

## 4. Emergency Donor Outreach & Privacy
- For `Urgent` and `Critical` hospital requests, the platform matches eligible donors of the requested blood group within the hospital's city.
- Donor SMS notifications are gated by the **`SmsAlerts`** feature flag in Azure App Configuration and authenticated using the SMS key stored in **Azure Key Vault**.
- AI agents may surface eligible donor availability (name, blood group, city, contact eligibility) but must never expose authentication hashes, credentials, or full medical histories.
