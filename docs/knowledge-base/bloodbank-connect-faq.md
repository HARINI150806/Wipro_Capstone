# BloodBank Connect – Frequently Asked Questions (FAQ)

## Q1: Who are the three user roles in BloodBank Connect?
- **Admin:** Manages blood inventory, adds/expires blood units, fulfills hospital requests using FEFO, and creates donation camps.
- **Hospital:** Places normal, urgent, or critical blood requests and checks real-time stock and donor availability.
- **Donor:** Registers with eligibility verification (age 18–65, 90-day cooldown) and enrolls in donation camps.

## Q2: How does donor matching work when blood stock is low?
- When stock for a blood group (for example, `O-` or `A+`) is insufficient in a city, the system filters donors who match the requested `BloodGroupId` and `City`, are marked `IsEligible = true`, are aged `18–65`, and have completed the 90-day cooldown since `LastDonationDate`.

## Q3: What happens when an Urgent blood request is submitted?
- An `UrgentRequest` event is sent asynchronously over Azure Service Bus. Matching eligible donors in that city are identified, and if the `SmsAlerts` feature flag is enabled, SMS alerts are dispatched using the SMS key retrieved from Azure Key Vault.

## Q4: What actions require human confirmation in the AI Agent?
- Read-only queries—finding eligible donors, checking blood stock levels, and searching policy documents—run automatically without altering data.
- State-changing actions such as **creating or submitting a blood request**, allocating blood units, or triggering bulk donor notifications **require explicit user confirmation** before execution.
