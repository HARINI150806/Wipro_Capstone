using BloodBankConnect.Contracts.Cloud;
using BloodBankConnect.DonorService.Api.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.FeatureManagement;
using Moq;

namespace BloodBankConnect.Tests;

public class SmsFeatureFlagM3Tests
{
    [Fact]
    public async Task SendUrgentDonorAlertAsync_WhenFeatureFlagDisabled_SkipsSmsDispatch()
    {
        var featureManagerMock = new Mock<IFeatureManager>();
        featureManagerMock.Setup(f => f.IsEnabledAsync(FeatureFlags.SmsAlerts)).ReturnsAsync(false);

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Sms:ApiKey"] = "key-from-kv-12345" })
            .Build();

        var service = new SmsAlertService(featureManagerMock.Object, config, NullLogger<SmsAlertService>.Instance);

        var result = await service.SendUrgentDonorAlertAsync("Aarav Sharma", "9876543210", "O-", "Chennai", 1);

        Assert.False(result.Sent);
        Assert.Equal("FeatureFlagDisabled", result.Reason);
    }

    [Fact]
    public async Task SendUrgentDonorAlertAsync_WhenFeatureFlagEnabledAndKeyPresent_DispatchesSms()
    {
        var featureManagerMock = new Mock<IFeatureManager>();
        featureManagerMock.Setup(f => f.IsEnabledAsync(FeatureFlags.SmsAlerts)).ReturnsAsync(true);

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Sms:ApiKey"] = "kv-sms-secret-9988" })
            .Build();

        var service = new SmsAlertService(featureManagerMock.Object, config, NullLogger<SmsAlertService>.Instance);

        var result = await service.SendUrgentDonorAlertAsync("Aarav Sharma", "9876543210", "O-", "Chennai", 2);

        Assert.True(result.Sent);
        Assert.Equal("Dispatched", result.Reason);
    }

    [Fact]
    public async Task SendUrgentDonorAlertAsync_WhenFeatureFlagEnabledAndKeyMissing_ReportsMissingSmsApiKey()
    {
        var featureManagerMock = new Mock<IFeatureManager>();
        featureManagerMock.Setup(f => f.IsEnabledAsync(FeatureFlags.SmsAlerts)).ReturnsAsync(true);

        var config = new ConfigurationBuilder().Build();
        var service = new SmsAlertService(featureManagerMock.Object, config, NullLogger<SmsAlertService>.Instance);

        var result = await service.SendUrgentDonorAlertAsync("Aarav Sharma", "9876543210", "O-", "Chennai", 3);

        Assert.False(result.Sent);
        Assert.Equal("MissingSmsApiKey", result.Reason);
    }
}
