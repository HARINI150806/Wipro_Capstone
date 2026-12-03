namespace BloodBankConnect.Web.Models.Enums;

public enum UserRole
{
    Admin = 1,
    Hospital = 2,
    Donor = 3
}

public enum BloodUnitStatus
{
    Available = 1,
    Allocated = 2,
    Expired = 3,
    Discarded = 4
}

public enum RequestUrgency
{
    Normal = 1,
    Urgent = 2,
    Critical = 3
}

public enum RequestStatus
{
    Pending = 1,
    PartiallyFulfilled = 2,
    Fulfilled = 3,
    Cancelled = 4
}

public enum CampStatus
{
    Scheduled = 1,
    Ongoing = 2,
    Completed = 3,
    Cancelled = 4
}

public enum AttendanceStatus
{
    Registered = 1,
    Attended = 2,
    Cancelled = 3
}
