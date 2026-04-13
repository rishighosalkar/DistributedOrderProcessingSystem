using Microsoft.EntityFrameworkCore;
using OrderService.Consumers;
using OrderService.Domain;
using OrderService.IdempotencyStore;
using SharedContracts.Messaging;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Database - InMemory for dev, swap to PostgreSQL via config
builder.Services.AddDbContext<OrderDbContext>(opt =>
    opt.UseInMemoryDatabase("OrdersDb"));

// Idempotency
builder.Services.AddSingleton<IIdempotencyService, InMemoryIdempotencyService>();

// Event bus - singleton shared between publisher and consumer
var eventBus = new InMemoryEventBus();
builder.Services.AddSingleton<IEventPublisher>(eventBus);
builder.Services.AddSingleton<IEventConsumer>(eventBus);

// Saga orchestrator
builder.Services.AddHostedService<OrderSagaOrchestrator>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();
app.Run();
