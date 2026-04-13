using NotificationService.Consumers;
using NotificationService.Infrastructure;
using SharedContracts.Messaging;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddSingleton<INotificationSender, ConsoleNotificationSender>();

var eventBus = new InMemoryEventBus();
builder.Services.AddSingleton<IEventPublisher>(eventBus);
builder.Services.AddSingleton<IEventConsumer>(eventBus);

builder.Services.AddHostedService<NotificationEventConsumer>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.MapGet("/health", () => Results.Ok("Notification Service is running"));

app.Run();
