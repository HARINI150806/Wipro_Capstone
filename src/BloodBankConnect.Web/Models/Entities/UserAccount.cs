using System.ComponentModel.DataAnnotations;
using BloodBankConnect.Web.Models.Enums;

namespace BloodBankConnect.Web.Models.Entities;

/// <summary>
/// Additional Supporting Entity for M1 role-based Cookie/Session authentication (Admin, Hospital, Donor).
/// </summary>
public class UserAccount
{
    public int UserAccountId { get; set; }

    [Required]
    [EmailAddress]
    [StringLength(150)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [StringLength(256)]
    public string PasswordHash { get; set; } = string.Empty;

    [Required]
    [StringLength(120)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    public UserRole Role { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Donor? Donor { get; set; }
    public Hospital? Hospital { get; set; }
}
