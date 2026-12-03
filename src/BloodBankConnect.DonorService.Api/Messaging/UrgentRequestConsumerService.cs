using System.Text.Json;
using Azure.Messaging.ServiceBus;
using BloodBankConnect.Contracts.Events;
using BloodBankConnect.DonorService.Api.Services;

namespace BloodBankConnect.DonorService.Api.Messaging;

/// <summary>
/// Subscribes to Azure Service Bus UrgentRequest events and identifies eligible donors to alert.
/// </summary>
public class UrgentRequestConsumerService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<UrgentRequestConsumerService> _logger;
    private ServiceBusClient? _client;
    private ServiceBusProcessor? _processor;

    public UrgentRequestConsumerService(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<UrgentRequestConsumerService> logger)
    {
        _scopeFactory = scopeFactory;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var connectionString = _configuration["ServiceBus:ConnectionString"];
        var queueOrTopic = _configuration["ServiceBus:UrgentRequestQueue"] ?? "urgent-requests";

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            _logger.LogInformation("ServiceBus:ConnectionString is not configured. UrgentRequest consumer is running in standby mode.");
            return;
        }

        _client = new ServiceBusClient(connectionString);
        _processor = _client.CreateProcessor(queueOrTopic, new ServiceBusProcessorOptions
        {
            AutoCompleteMessages = false,
            MaxConcurrentCalls = 2
        });

        _processor.ProcessMessageAsync += async args =>
        {
            var body = args.Message.Body.ToString();
            var evt = JsonSerializer.Deserialize<UrgentRequestIntegrationEvent>(body);
            if (evt is not null)
            {
                using var scope = _scopeFactory.CreateScope();
                var donorService = scope.ServiceProvider.GetRequiredService<IDonorDomainService>();
                var smsService = scope.ServiceProvider.GetRequiredService<ISmsAlertService>();
                var matchingDonors = await donorService.FindEligibleAsync(evt.City, evt.BloodGroupId);

                _logger.LogWarning(
                    "UrgentRequest #{RequestId} ({Group}, {City}): Alerting {Count} eligible matching donor(s).",
                    evt.RequestId,
                    evt.BloodGroupCode,
                    evt.City,
                    matchingDonors.Count);

                foreach (var donor in matchingDonors)
                {
                    await smsService.SendUrgentDonorAlertAsync(
                        donor.FullName,
                        donor.Phone,
                        evt.BloodGroupCode,
                        evt.City,
                        evt.RequestId);
                }
            }

            await args.CompleteMessageAsync(args.Message, args.CancellationToken);
        };

        _processor.ProcessErrorAsync += args =>
        {
            _logger.LogError(args.Exception, "Azure Service Bus processor error on {EntityPath}.", args.EntityPath);
            return Task.CompletedTask;
        };

        await _processor.StartProcessingAsync(stoppingToken);
        await Task.Delay(Timeout.Infinite, stoppingToken);
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_processor is not null)
        {
            await _processor.StopProcessingAsync(cancellationToken);
            await _processor.DisposeAsync();
        }
        if (_client is not null)
        {
            await _client.DisposeAsync();
        }
        await base.StopAsync(cancellationToken);
    }
}
