namespace Notification.Api.Controllers.Public;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Notification.Api.Extensions;
using Notification.Application.Services.ServiceEvents;
using Notification.Application.Services.WalletEvents;

[ApiController]
[Route("api/v1/notifications/wallet-topups")]
[Authorize(Policy = WalletNotificationAuth.Policy)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class WalletTopupsController(IWalletEventService service) : ControllerBase
{
    /// <summary>Accepts a settled Stripe wallet top-up confirmation from Wallet.</summary>
    [HttpPost]
    [RequestSizeLimit(16384)]
    [ProducesResponseType(typeof(ServiceEventResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Create([FromBody] WalletTopupEventRequest request, CancellationToken ct) =>
        Ok(await service.CreateTopupAsync(request, ct));
}
