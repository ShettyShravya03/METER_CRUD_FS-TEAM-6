using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using MDMS.Application.DTOs;
using MDMS.Application.Interfaces;
using MDMS.Application.Options;

namespace MDMS.Infrastructure.Messaging;

// Registered as a singleton: one long-lived connection, one short-lived
// channel per batch. Publisher confirms are on, so a message counts as
// published only after the broker has accepted it.
public sealed class RabbitMqMeterCommandPublisher(
    IOptions<RabbitMqOptions> options,
    ILogger<RabbitMqMeterCommandPublisher> logger)
    : IMeterCommandPublisher, IAsyncDisposable
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private IConnection? connection;

    public async Task<IReadOnlyCollection<Guid>> PublishAsync(
        IReadOnlyCollection<MeterCommandMessage> messages,
        CancellationToken ct = default)
    {
        var published = new List<Guid>();

        if (messages.Count == 0)
            return published;

        var o = options.Value;

        await gate.WaitAsync(ct);
        try
        {
            var conn = await GetConnectionAsync(o, ct);

            await using var channel = await conn.CreateChannelAsync(
                new CreateChannelOptions(
                    publisherConfirmationsEnabled: true,
                    publisherConfirmationTrackingEnabled: true),
                ct);

            await RabbitMqTopology.DeclareAsync(channel, o, ct);

            foreach (var message in messages)
            {
                var body = JsonSerializer.SerializeToUtf8Bytes(message);

                var props = new BasicProperties
                {
                    Persistent = true,
                    ContentType = "application/json",
                    MessageId = message.CommandId.ToString()
                };

                await channel.BasicPublishAsync(
                    exchange: o.Exchange,
                    routingKey: o.RoutingKey,
                    mandatory: false,
                    basicProperties: props,
                    body: body,
                    cancellationToken: ct);

                published.Add(message.CommandId);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex,
                "RabbitMQ publish failed after {Published} of {Total} message(s).",
                published.Count, messages.Count);

            // Drop the connection so the next call reconnects cleanly.
            await ResetConnectionAsync();
        }
        finally
        {
            gate.Release();
        }

        return published;
    }

    private async Task<IConnection> GetConnectionAsync(
        RabbitMqOptions o, CancellationToken ct)
    {
        if (connection is { IsOpen: true })
            return connection;

        await ResetConnectionAsync();

        connection = await RabbitMqTopology.CreateFactory(o)
            .CreateConnectionAsync(ct);

        return connection;
    }

    private async Task ResetConnectionAsync()
    {
        var old = connection;
        connection = null;

        if (old != null)
        {
            try { await old.DisposeAsync(); }
            catch { /* already broken */ }
        }
    }

    public async ValueTask DisposeAsync()
    {
        await ResetConnectionAsync();
        gate.Dispose();
    }
}
