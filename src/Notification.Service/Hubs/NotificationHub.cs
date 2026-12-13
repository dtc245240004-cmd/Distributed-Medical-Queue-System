using Microsoft.AspNetCore.SignalR;

namespace Notification.Service.Hubs;

public sealed class NotificationHub : Hub
{
    public async Task JoinDoctorGroup(Guid doctorId)
    {
        if (doctorId == Guid.Empty)
        {
            throw new HubException("Invalid doctor ID.");
        }

        await Groups.AddToGroupAsync(
            Context.ConnectionId,
            GetDoctorGroupName(doctorId));
    }

    public async Task LeaveDoctorGroup(Guid doctorId)
    {
        if (doctorId == Guid.Empty)
        {
            throw new HubException("Invalid doctor ID.");
        }

        await Groups.RemoveFromGroupAsync(
            Context.ConnectionId,
            GetDoctorGroupName(doctorId));
    }

    public static string GetDoctorGroupName(Guid doctorId)
    {
        return $"doctor:{doctorId}";
    }
}
