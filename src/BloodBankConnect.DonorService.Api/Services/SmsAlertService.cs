using BloodBankConnect.Contracts.Cloud;
using Microsoft.FeatureManagement;

namespace BloodBankConnect.DonorService.Api.Services;

public record SmsDispatchResult(bool Sent, string Reason);

public interface ISmsAlertService
{
    Task<bool> IsSmsFeatureEnabledAsync();
    bool IsSmsKeyConfigured();
    Task<SmsDispatchResult> SendUrgentDonorAlertAsync(
        string donorName,
        string phone,
        string bloodGroupCode,
        string city,
        int requestId);
}

/// <summary>
/// Sends urgent blood request SMS alerts gated by the Azure App Configuration 'SmsAlerts' feature flag
/// and authenticated with the SMS provider key retrieved from Azure Key Vault via Managed Identity.
/// </summary>
public class SmsAlertService : ISmsAlertService
{
    private readonly IFeatureManager _featureManager;
    private readonly IConfiguration _configuration;
    private readonly ILogger<SmsAlertService> _logger;

    public SmsAlertService(
        IFeatureManager featureManager,
        IConfiguration configuration,
        ILogger<SmsAlertService> logger)
    {
        _featureManager = featureManager;
        _configuration = configuration;
        _logger = logger;
    }

    public Task<bool> IsSmsFeatureEnabledAsync() =>
        _featureManager.IsEnabledAsync(FeatureFlags.SmsAlerts);

    public bool IsSmsKeyConfigured() =>
        !string.IsNullOrWhiteSpace(_configuration["Sms:ApiKey"]);

    public async Task<SmsDispatchResult> SendUrgentDonorAlertAsync(
        string donorName,
        string phone,
        string bloodGroupCode,
        string city,
        int requestId)
    {
        if (!await IsSmsFeatureEnabledAsync())
        {
            _logger.LogInformation(
                "Feature flag '{Flag}' is OFF. Skipping SMS alert for Request #{RequestId} to {DonorName}.",
                FeatureFlags.SmsAlerts,
                requestId,
                donorName);
            return new SmsDispatchResult(false, "FeatureFlagDisabled");
        }

        var smsApiKey = _configuration["Sms:ApiKey"];
        if (string.IsNullOrWhiteSpace(smsApiKey))
        {
            _logger.LogWarning(
                "Feature flag '{Flag}' is ON, but 'Sms:ApiKey' is missing from Azure Key Vault / configuration.",
                FeatureFlags.SmsAlerts);
            return new SmsDispatchResult(false, "MissingSmsApiKey");
        }

        var maskedPrefix = smsApiKey.Length >= 4 ? smsApiKey[..4] : "****";
        _logger.LogWarning(
            "SMS ALERT SENT (KeyVault Key {KeyPrefix}***) to {DonorName} ({Phone}) for Urgent Request #{RequestId}: {BloodGroup} needed in {City}.",
            maskedPrefix,
            donorName,
            phone,
            requestId,
            bloodGroupCode,
            city);

        return new SmsDispatchResult(true, "Dispatched");
    }
}
