using System.Net.Http.Json;
using BloodBankConnect.Contracts.Dtos;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace BloodBankConnect.Functions;

/// <summary>
/// Timer-triggered Azure Function that flags blood units nearing expiry (within 7 days) or past expiry.
/// </summary>
public class FlagNearExpiryUnitsFunction
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<FlagNearExpiryUnitsFunction> _logger;

    public FlagNearExpiryUnitsFunction(
        IHttpClientFactory httpClientFactory,
        ILogger<FlagNearExpiryUnitsFunction> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    [Function(nameof(FlagNearExpiryUnitsFunction))]
    public async Task Run([TimerTrigger("0 0 2 * * *")] TimerInfo timerInfo)
    {
        _logger.LogInformation("FlagNearExpiryUnitsFunction triggered at {UtcNow}.", DateTime.UtcNow);

        var client = _httpClientFactory.CreateClient("GatewayClient");
        var response = await client.PostAsync("gateway/inventory/flag-expiring?days=7", null);
        response.EnsureSuccessStatusCode();

        var summary = await response.Content.ReadFromJsonAsync<ExpiryCheckResponseDto>();
        if (summary is not null)
        {
            _logger.LogWarning(
                "Expiry scan completed: {Expired} unit(s) marked Expired; {NearExpiry} unit(s) nearing expiry ({Codes}).",
                summary.ExpiredUnitsFlagged,
                summary.NearingExpiryUnitsCount,
                string.Join(", ", summary.NearingExpiryUnitCodes));
        }
    }
}
