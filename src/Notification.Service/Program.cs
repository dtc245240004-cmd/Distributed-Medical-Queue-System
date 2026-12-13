using Notification.Service.Hubs;
using Notification.Service.Messaging;
using RabbitMQ.Client;

var builder = WebApplication.CreateBuilder(args);

// OpenAPI.
builder.Services.AddOpenApi();

// SignalR.
builder.Services.AddSignalR();

// RabbitMQ configuration.
var rabbitMqHost = builder.Configuration["RabbitMQ:Host"] ?? "localhost";
var rabbitMqPort = builder.Configuration.GetValue<int>("RabbitMQ:Port", 5672);
var rabbitMqUsername = builder.Configuration["RabbitMQ:Username"];
var rabbitMqPassword = builder.Configuration["RabbitMQ:Password"];

if (string.IsNullOrWhiteSpace(rabbitMqUsername) ||
    string.IsNullOrWhiteSpace(rabbitMqPassword))
{
    throw new InvalidOperationException(
        "RabbitMQ credentials are missing.");
}

builder.Services.AddSingleton<IConnectionFactory>(_ =>
    new ConnectionFactory
    {
        HostName = rabbitMqHost,
        Port = rabbitMqPort,
        UserName = rabbitMqUsername,
        Password = rabbitMqPassword
    });

// RabbitMQ notification consumer.
builder.Services.AddHostedService<RabbitMqNotificationConsumer>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapGet("/health", () => Results.Ok(new
{
    service = "Notification.Service",
    status = "Healthy"
}));

// SignalR endpoint.
app.MapHub<NotificationHub>("/hubs/notifications");

app.Run();
