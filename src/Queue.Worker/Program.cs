using Appointment.Api.Data;
using Microsoft.EntityFrameworkCore;
using Queue.Worker.Messaging;
using RabbitMQ.Client;
using Queue.Worker;

var builder = Host.CreateApplicationBuilder(args);

// PostgreSQL configuration.
var connectionString = builder.Configuration
    .GetConnectionString("DefaultConnection");

if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Database connection string is missing.");
}

builder.Services.AddDbContext<MedicalQueueDbContext>(options =>
    options.UseNpgsql(connectionString));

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

// Register messaging services.
builder.Services.AddSingleton<QueueMessageProcessor>();
builder.Services.AddSingleton<RabbitMqNotificationPublisher>();
builder.Services.AddSingleton<RabbitMqConsumer>();

// Register background worker.
builder.Services.AddHostedService<Worker>();

var host = builder.Build();

host.Run();
