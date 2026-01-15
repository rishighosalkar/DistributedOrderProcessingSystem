namespace OrderService.IdempotencyStore
{
    public interface IIdempotencyService
    {
        Task<bool> ExistsAsync(string Key);
        Task<T?> GetResponseAsync<T>(string Key);
        Task SaveResponseAsync<T>(string Key, T Value);
    }
}
