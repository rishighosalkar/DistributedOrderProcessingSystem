using InventoryService.Consumers;
using InventoryService.Domain;
using InventoryService.Infrastructure;
using Microsoft.EntityFrameworkCore;
using SharedContracts.Messaging;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddDbContext<InventoryDbContext>(opt =>
    opt.UseInMemoryDatabase("InventoryDb"));

builder.Services.AddScoped<IInventoryReservationService, InventoryReservationService>();

var eventBus = new InMemoryEventBus();
builder.Services.AddSingleton<IEventPublisher>(eventBus);
builder.Services.AddSingleton<IEventConsumer>(eventBus);

builder.Services.AddHostedService<InventoryEventConsumer>();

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
