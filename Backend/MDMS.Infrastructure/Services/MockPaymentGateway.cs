using Microsoft.Extensions.Options;
using MDMS.Application.Interfaces;
using MDMS.Application.Options;

namespace MDMS.Infrastructure.Services;

// Dummy gateway. It never contacts a provider, never sees card data and never
// moves money: it only decides success or failure and returns a reference.
public class MockPaymentGateway(
    IOptions<PaymentOptions> options) : IPaymentGateway
{
    public Task<GatewayResult> ChargeAsync(
        GatewayCharge charge,
        CancellationToken ct = default)
    {
        var reference =
            $"MOCK-{DateTime.UtcNow:yyyyMMddHHmmss}-" +
            Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();

        bool success;

        if (options.Value.AllowForcedOutcome &&
            string.Equals(charge.ForcedOutcome, "Success",
                StringComparison.OrdinalIgnoreCase))
            success = true;
        else if (options.Value.AllowForcedOutcome &&
            string.Equals(charge.ForcedOutcome, "Failure",
                StringComparison.OrdinalIgnoreCase))
            success = false;
        else
            success = Random.Shared.NextDouble() < options.Value.SuccessRate;

        return Task.FromResult(new GatewayResult(
            success,
            reference,
            success ? null : "Simulated payment declined."));
    }
}
