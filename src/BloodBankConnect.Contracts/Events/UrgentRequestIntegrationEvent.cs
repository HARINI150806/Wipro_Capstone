using BloodBankConnect.Contracts.Enums;

namespace BloodBankConnect.Contracts.Events;

public record UrgentRequestIntegrationEvent(
    int RequestId,
    int HospitalId,
    string HospitalName,
    string City,
    int BloodGroupId,
    string BloodGroupCode,
    int UnitsRequired,
    RequestUrgency UrgencyLevel,
    DateTime RequiredByDate,
    DateTime RaisedAtUtc);
