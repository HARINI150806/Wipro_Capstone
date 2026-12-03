using System.Net.Http.Json;
using Azure.Messaging.EventGrid;
using BloodBankConnect.Contracts.Dtos;
using BloodBankConnect.Contracts.Events;
using Microsoft.Azure.Functions.Worker;
using Microsoft.DurableTask;
using Microsoft.DurableTask.Client;
using Microsoft.Extensions.Logging;

namespace BloodBankConnect.Functions;

/// <summary>
/// Event Grid + Durable Functions orchestration to alert eligible matching donors on UrgentRequest events.
/// </summary>
public class UrgentRequestAlertFunctions
{
    private readonly IHttpClientFactory _httpClientFactory;

    public UrgentRequestAlertFunctions(IHttpClientFactory httpClientFactory)
    {
        _httpClientFactory = httpClientFactory;
    }

    [Function(nameof(UrgentRequestEventGridTrigger))]
    public async Task UrgentRequestEventGridTrigger(
        [EventGridTrigger] EventGridEvent eventGridEvent,
        [DurableClient] DurableTaskClient durableClient,
        FunctionContext context)
    {
        var logger = context.GetLogger(nameof(UrgentRequestEventGridTrigger));
        var urgentEvent = eventGridEvent.Data.ToObjectFromJson<UrgentRequestIntegrationEvent>();

        if (urgentEvent is null)
        {
            logger.LogWarning("Received EventGrid event {Id} with empty payload.", eventGridEvent.Id);
            return;
        }

        var instanceId = await durableClient.ScheduleNewOrchestrationInstanceAsync(
            nameof(UrgentRequestAlertOrchestrator),
            urgentEvent);

        logger.LogInformation(
            "Started UrgentRequestAlertOrchestrator instance {InstanceId} for Request #{RequestId}.",
            instanceId,
            urgentEvent.RequestId);
    }

    [Function(nameof(UrgentRequestAlertOrchestrator))]
    public static async Task<int> UrgentRequestAlertOrchestrator(
        [OrchestrationTrigger] TaskOrchestrationContext context)
    {
        var urgentEvent = context.GetInput<UrgentRequestIntegrationEvent>()!;
        var matchingDonors = await context.CallActivityAsync<List<DonorDto>>(
            nameof(FetchEligibleDonorsActivity),
            urgentEvent);

        var alertTasks = matchingDonors
            .Select(donor => context.CallActivityAsync(nameof(DispatchDonorAlertActivity), new DonorAlertInput(urgentEvent, donor)))
            .ToList();

        await Task.WhenAll(alertTasks);

        await context.CallActivityAsync(
            nameof(RecordAlertAuditActivity),
            $"Request #{urgentEvent.RequestId} ({urgentEvent.BloodGroupCode} in {urgentEvent.City}): alerted {matchingDonors.Count} donor(s).");

        return matchingDonors.Count;
    }

    [Function(nameof(FetchEligibleDonorsActivity))]
    public async Task<List<DonorDto>> FetchEligibleDonorsActivity(
        [ActivityTrigger] UrgentRequestIntegrationEvent urgentEvent)
    {
        var client = _httpClientFactory.CreateClient("GatewayClient");
        var url = $"gateway/donors/eligible?city={Uri.EscapeDataString(urgentEvent.City)}&bloodGroupId={urgentEvent.BloodGroupId}";
        return await client.GetFromJsonAsync<List<DonorDto>>(url) ?? new List<DonorDto>();
    }

    [Function(nameof(DispatchDonorAlertActivity))]
    public static Task DispatchDonorAlertActivity(
        [ActivityTrigger] DonorAlertInput input,
        FunctionContext context)
    {
        var logger = context.GetLogger(nameof(DispatchDonorAlertActivity));
        logger.LogWarning(
            "ALERTING DONOR {DonorName} ({Phone}) for Urgent Request #{RequestId}: {Units} unit(s) of {Group} needed at {Hospital} ({City}).",
            input.Donor.FullName,
            input.Donor.Phone,
            input.UrgentEvent.RequestId,
            input.UrgentEvent.UnitsRequired,
            input.UrgentEvent.BloodGroupCode,
            input.UrgentEvent.HospitalName,
            input.UrgentEvent.City);

        return Task.CompletedTask;
    }

    [Function(nameof(RecordAlertAuditActivity))]
    public static Task RecordAlertAuditActivity(
        [ActivityTrigger] string summary,
        FunctionContext context)
    {
        var logger = context.GetLogger(nameof(RecordAlertAuditActivity));
        logger.LogInformation("Durable Alert Audit: {Summary}", summary);
        return Task.CompletedTask;
    }

    public record DonorAlertInput(UrgentRequestIntegrationEvent UrgentEvent, DonorDto Donor);
}
