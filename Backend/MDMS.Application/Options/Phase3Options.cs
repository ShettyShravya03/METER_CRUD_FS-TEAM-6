namespace MDMS.Application.Options;

// Section "Billing". One fixed tariff and one alert threshold (Phase 3 scope).
public class BillingOptions
{
    public const string Section = "Billing";

    // INR per kWh.
    public decimal TariffPerUnit { get; set; } = 5m;

    // Monthly consumption (kWh) strictly above this raises an alert.
    public decimal HighConsumptionThresholdKwh { get; set; } = 270m;

    // Days after the period end that the bill is due.
    public int DueDays { get; set; } = 10;
}

// Section "Payments". Mock gateway only: no real provider is ever called.
public class PaymentOptions
{
    public const string Section = "Payments";

    // Probability (0-1) that a random simulated payment succeeds.
    public double SuccessRate { get; set; } = 0.8;

    // Lets the caller force "Success" or "Failure" (for demos and tests).
    public bool AllowForcedOutcome { get; set; } = true;
}

// Section "RabbitMq". Shared by the API (publisher) and the Worker (consumer).
public class RabbitMqOptions
{
    public const string Section = "RabbitMq";

    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 5672;
    public string UserName { get; set; } = "guest";
    public string Password { get; set; } = "guest";
    public string VirtualHost { get; set; } = "/";

    public string Exchange { get; set; } = "mdms.commands";
    public string Queue { get; set; } = "mdms.meter-commands";
    public string RoutingKey { get; set; } = "meter.command";
}

// Section "Worker".
public class WorkerOptions
{
    public const string Section = "Worker";

    // Unacknowledged messages the broker may hand this consumer at once.
    public int Prefetch { get; set; } = 4;

    // Bounded retries for transient failures (attempts, not extra retries).
    public int MaxAttempts { get; set; } = 3;

    // Seconds to wait between attempts (multiplied by the attempt number).
    public int RetryDelaySeconds { get; set; } = 2;

    // A command left in Processing longer than this is considered abandoned
    // (the worker crashed) and may be claimed again.
    public int StaleProcessingSeconds { get; set; } = 60;

    // 0-100. Chance that the simulated meter gateway throws a transient
    // error. Keep 0 normally; raise it to demonstrate retries.
    public int SimulatedTransientFailurePercent { get; set; } = 0;

    // Upper bound (ms) of the simulated meter latency.
    public int SimulatedLatencyMs { get; set; } = 600;
}
