using System.Text.Json;
using MSM.COMMON.Dtos;

namespace MSM.BL.Abstract;

public interface IAzureDevOpsWebhookService
{
    Task<WebhookAckDto> ProcessAsync(JsonElement payload, CancellationToken cancellationToken = default);
}
