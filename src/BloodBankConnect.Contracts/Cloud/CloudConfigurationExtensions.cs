using Azure.Identity;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.AzureAppConfiguration;
using Microsoft.FeatureManagement;

namespace BloodBankConnect.Contracts.Cloud;

public static class FeatureFlags
{
    public const string SmsAlerts = "SmsAlerts";
}

public static class CloudConfigurationExtensions
{
    /// <summary>
    /// Configures Azure Key Vault (via Managed Identity / DefaultAzureCredential),
    /// Azure App Configuration (shared settings + feature flags), and FeatureManagement.
    /// </summary>
    public static WebApplicationBuilder AddBloodBankCloudConfigAndSecrets(this WebApplicationBuilder builder)
    {
        var credential = new DefaultAzureCredential();

        var keyVaultUri = builder.Configuration["KeyVault:VaultUri"];
        if (!string.IsNullOrWhiteSpace(keyVaultUri))
        {
            builder.Configuration.AddAzureKeyVault(new Uri(keyVaultUri), credential);
        }

        var appConfigEndpoint = builder.Configuration["AppConfiguration:Endpoint"];
        if (!string.IsNullOrWhiteSpace(appConfigEndpoint))
        {
            builder.Configuration.AddAzureAppConfiguration(options =>
            {
                options.Connect(new Uri(appConfigEndpoint), credential)
                    .Select(KeyFilter.Any, LabelFilter.Null)
                    .ConfigureKeyVault(kv => kv.SetCredential(credential))
                    .UseFeatureFlags();
            });

            builder.Services.AddAzureAppConfiguration();
        }

        builder.Services.AddFeatureManagement();
        return builder;
    }

    public static WebApplication UseBloodBankAppConfiguration(this WebApplication app)
    {
        if (!string.IsNullOrWhiteSpace(app.Configuration["AppConfiguration:Endpoint"]))
        {
            app.UseAzureAppConfiguration();
        }

        return app;
    }
}
