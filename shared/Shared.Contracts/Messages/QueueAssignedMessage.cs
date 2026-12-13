namespace Shared.Contracts.Messages;

public record QueueAssignedMessage(
    Guid AppointmentId,
    Guid DoctorId,
    int QueueNumber,
    string Status,
    DateTime AssignedAt
);
