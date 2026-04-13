using Confluent.Kafka;

namespace SharedContracts.Messaging;

public class KafkaEventConsumer : IEventConsumer
{
    private readonly string _bootstrapServers;
    private readonly string _groupId;

    public KafkaEventConsumer(string bootstrapServers, string groupId)
    {
        _bootstrapServers = bootstrapServers;
        _groupId = groupId;
    }

    public Task StartAsync(string topic, Func<string, Task> handler, CancellationToken ct = default)
    {
        _ = Task.Run(async () =>
        {
            var config = new ConsumerConfig
            {
                BootstrapServers = _bootstrapServers,
                GroupId = _groupId,
                AutoOffsetReset = AutoOffsetReset.Earliest
            };

            using var consumer = new ConsumerBuilder<string, string>(config).Build();
            consumer.Subscribe(topic);

            while (!ct.IsCancellationRequested)
            {
                try
                {
                    var result = consumer.Consume(ct);
                    await handler(result.Message.Value);
                }
                catch (OperationCanceledException) { break; }
                catch (Exception ex)
                {
                    Console.Error.WriteLine($"Consumer error on {topic}: {ex.Message}");
                    await Task.Delay(1000, ct);
                }
            }
        }, ct);

        return Task.CompletedTask;
    }
}
