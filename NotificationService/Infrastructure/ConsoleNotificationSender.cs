namespace NotificationService.Infrastructure;

public interface INotificationSender
{
    Task SendAsync(string userId, string subject, string body, CancellationToken ct = default);
}

public class ConsoleNotificationSender : INotificationSender
{
    private readonly ILogger<ConsoleNotificationSender> _logger;

    public ConsoleNotificationSender(ILogger<ConsoleNotificationSender> logger) => _logger = logger;

    public Task SendAsync(string userId, string subject, string body, CancellationToken ct = default)
    {
        _logger.LogInformation("[NOTIFICATION] To: {UserId} | Subject: {Subject} | {Body}", userId, subject, body);
        return Task.CompletedTask;
    }
}
