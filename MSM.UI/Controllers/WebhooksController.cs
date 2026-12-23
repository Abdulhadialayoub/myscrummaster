using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MSM.BL.Abstract;
using MSM.COMMON.Dtos;

namespace MSM.UI.Controllers;

[ApiController]
[Route("api/webhooks")]
[EnableRateLimiting("msm-api")]
public class WebhooksController(IAzureDevOpsWebhookService webhookService) : ControllerBase
{
    [HttpPost("azure-devops")]
    [EndpointSummary("Receive Azure DevOps push and pull request events")]
    public async Task<ActionResult<WebhookAckDto>> ReceiveAzureDevOps(
        [FromBody] JsonElement payload,
        CancellationToken cancellationToken)
    {
        var ack = await webhookService.ProcessAsync(payload, cancellationToken);
        return Ok(ack);
    }
}
