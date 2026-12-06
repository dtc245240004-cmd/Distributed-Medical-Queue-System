namespace Shared.Contracts.Messages;

public record QueueRequestMessage(
    Guid AppointmentId,
    Guid DoctorId,
    DateTime RequestedAt
);
