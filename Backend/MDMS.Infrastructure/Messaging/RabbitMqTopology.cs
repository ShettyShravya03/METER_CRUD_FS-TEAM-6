using RabbitMQ.Client;
using MDMS.Application.Options;

namespace MDMS.Infrastructure.Messaging;

// Declared identically by the publisher and the consumer, so whichever
// starts first creates the topology and the other finds it unchanged.
public static class RabbitMqTopology
{
    public static async Task DeclareAsync(
        IChannel channel,
        RabbitMqOptions options,
        CancellationToken ct = default)
    {
        await channel.ExchangeDeclareAsync(
            exchange: options.Exchange,
            type: ExchangeType.Direct,
            durable: true,
            autoDelete: false,
            arguments: null,
            cancellationToken: ct);

        await channel.QueueDeclareAsync(
            queue: options.Queue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: ct);

        await channel.QueueBindAsync(
            queue: options.Queue,
            exchange: options.Exchange,
            routingKey: options.RoutingKey,
            arguments: null,
            cancellationToken: ct);
    }

    public static ConnectionFactory CreateFactory(RabbitMqOptions o) =>
        new()
        {
            HostName = o.Host,
            Port = o.Port,
            UserName = o.UserName,
            Password = o.Password,
            VirtualHost = o.VirtualHost,
            AutomaticRecoveryEnabled = true
        };
}
