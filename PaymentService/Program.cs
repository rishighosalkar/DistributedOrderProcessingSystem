using Microsoft.EntityFrameworkCore;
using PaymentService.Consumers;
using PaymentService.Domain;
using PaymentService.Infrastructure;
using SharedContracts.Messaging;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddDbContext<PaymentDbContext>(opt =>
    opt.UseInMemoryDatabase("PaymentsDb"));

builder.Services.AddSingleton<IPaymentGateway, MockPaymentGateway>();

var eventBus = new InMemoryEventBus();
builder.Services.AddSingleton<IEventPublisher>(eventBus);
builder.Services.AddSingleton<IEventConsumer>(eventBus);

builder.Services.AddHostedService<PaymentEventConsumer>();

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
