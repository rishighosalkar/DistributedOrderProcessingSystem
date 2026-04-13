using System.Collections.Concurrent;
using System.Text.Json;

namespace SharedContracts.Messaging;

public class InMemoryEventBus : IEventPublisher, IEventConsumer
{
    private readonly ConcurrentDictionary<string, List<Func<string, Task>>> _handlers = new();

    public async Task PublishAsync<T>(string topic, T message, CancellationToken ct = default)
    {
        var json = JsonSerializer.Serialize(message);
        if (_handlers.TryGetValue(topic, out var handlers))
        {
            foreach (var handler in handlers)
                await handler(json);
        }
    }

    public Task StartAsync(string topic, Func<string, Task> handler, CancellationToken ct = default)
    {
        _handlers.AddOrUpdate(topic,
            _ => new List<Func<string, Task>> { handler },
            (_, list) => { list.Add(handler); return list; });
        return Task.CompletedTask;
    }
}
