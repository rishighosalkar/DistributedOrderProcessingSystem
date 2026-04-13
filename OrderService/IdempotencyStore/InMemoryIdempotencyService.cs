using System.Collections.Concurrent;
using System.Text.Json;

namespace OrderService.IdempotencyStore;

public class InMemoryIdempotencyService : IIdempotencyService
{
    private readonly ConcurrentDictionary<string, string> _store = new();

    public Task<bool> ExistsAsync(string key) =>
        Task.FromResult(_store.ContainsKey(key));

    public Task<T?> GetResponseAsync<T>(string key) =>
        Task.FromResult(_store.TryGetValue(key, out var json)
            ? JsonSerializer.Deserialize<T>(json)
            : default);

    public Task SaveResponseAsync<T>(string key, T value)
    {
        _store[key] = JsonSerializer.Serialize(value);
        return Task.CompletedTask;
    }
}
