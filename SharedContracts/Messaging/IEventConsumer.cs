namespace SharedContracts.Messaging;

public interface IEventConsumer
{
    Task StartAsync(string topic, Func<string, Task> handler, CancellationToken ct = default);
}
