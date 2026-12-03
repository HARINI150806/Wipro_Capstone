using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace BloodBankConnect.Web.Validation;

/// <summary>
/// Validates that a date value is today or in the future (used for donation camps and blood requests).
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = false)]
public sealed class FutureOrTodayDateAttribute : ValidationAttribute, IClientModelValidator
{
    public FutureOrTodayDateAttribute()
        : base("Date cannot be in the past.")
    {
    }

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value is null)
        {
            return ValidationResult.Success;
        }

        if (value is DateTime dt && dt.Date < DateTime.Today)
        {
            return new ValidationResult(FormatErrorMessage(validationContext.DisplayName), new[] { validationContext.MemberName ?? string.Empty });
        }

        return ValidationResult.Success;
    }

    public void AddValidation(ClientModelValidationContext context)
    {
        context.Attributes.TryAdd("data-val", "true");
        context.Attributes.TryAdd("data-val-futureortoday", FormatErrorMessage(context.ModelMetadata.GetDisplayName()));
    }
}

/// <summary>
/// Validates that blood bag volume falls within standard clinical collection bounds (250 ml to 500 ml).
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = false)]
public sealed class ValidUnitVolumeAttribute : ValidationAttribute
{
    public int MinMl { get; }
    public int MaxMl { get; }

    public ValidUnitVolumeAttribute(int minMl = 250, int maxMl = 500)
        : base($"Blood unit volume must be between {minMl} ml and {maxMl} ml.")
    {
        MinMl = minMl;
        MaxMl = maxMl;
    }

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value is int volume && (volume < MinMl || volume > MaxMl))
        {
            return new ValidationResult(FormatErrorMessage(validationContext.DisplayName), new[] { validationContext.MemberName ?? string.Empty });
        }

        return ValidationResult.Success;
    }
}
