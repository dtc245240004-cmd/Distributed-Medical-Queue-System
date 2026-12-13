using Appointment.Api.Data;
using Appointment.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Shared.Contracts.Messages;

namespace Queue.Worker.Messaging;

public sealed class QueueMessageProcessor(
    IServiceScopeFactory scopeFactory,
    RabbitMqNotificationPublisher notificationPublisher,
    ILogger<QueueMessageProcessor> logger)
{
    public async Task ProcessAsync(
        QueueRequestMessage message,
        CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();

        var dbContext = scope.ServiceProvider
            .GetRequiredService<MedicalQueueDbContext>();

        await using var transaction =
            await dbContext.Database.BeginTransactionAsync(cancellationToken);

        // Lock the doctor row to prevent concurrent queue-number assignment.
        var doctor = await dbContext.Doctors
            .FromSqlInterpolated(
                $"SELECT * FROM \"Doctors\" WHERE \"Id\" = {message.DoctorId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);

        if (doctor is null)
        {
            logger.LogWarning(
                "Doctor {DoctorId} was not found for appointment {AppointmentId}",
                message.DoctorId,
                message.AppointmentId);

            await transaction.CommitAsync(cancellationToken);
            return;
        }

        var appointment = await dbContext.Appointments
            .FirstOrDefaultAsync(
                a => a.Id == message.AppointmentId,
                cancellationToken);

        if (appointment is null || appointment.Status == "Cancelled")
        {
            logger.LogWarning(
                "Appointment {AppointmentId} does not exist or was cancelled",
                message.AppointmentId);

            await transaction.CommitAsync(cancellationToken);
            return;
        }

        // Avoid assigning multiple queue numbers to the same appointment.
        var existingQueueNumber = await dbContext.QueueNumbers
            .AnyAsync(
                q => q.AppointmentId == message.AppointmentId,
                cancellationToken);

        if (existingQueueNumber)
        {
            logger.LogInformation(
                "Appointment {AppointmentId} already has a queue number",
                message.AppointmentId);

            await transaction.CommitAsync(cancellationToken);
            return;
        }

        var lastNumber = await dbContext.QueueNumbers
            .Where(q => q.DoctorId == message.DoctorId)
            .MaxAsync(q => (int?)q.Number, cancellationToken) ?? 0;

        var queueNumber = new QueueNumber
        {
            AppointmentId = appointment.Id,
            DoctorId = appointment.DoctorId,
            Number = lastNumber + 1,
            Status = "Waiting",
            CreatedAt = DateTime.UtcNow
        };

        appointment.Status = "Queued";

        dbContext.QueueNumbers.Add(queueNumber);

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        logger.LogInformation(
            "Assigned queue number {QueueNumber} to appointment {AppointmentId} for doctor {DoctorId}",
            queueNumber.Number,
            appointment.Id,
            doctor.Id);

        // Publish the notification only after the database transaction commits.
        var notification = new QueueAssignedMessage(
            appointment.Id,
            appointment.DoctorId,
            queueNumber.Number,
            queueNumber.Status,
            queueNumber.CreatedAt);

        await notificationPublisher.PublishAsync(
            notification,
            cancellationToken);
    }
}
