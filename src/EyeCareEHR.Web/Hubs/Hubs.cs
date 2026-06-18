using Microsoft.AspNetCore.SignalR;

namespace EyeCareEHR.Web.Hubs
{
    [Microsoft.AspNetCore.Authorization.Authorize]
    public class NotificationHub : Hub
    {
        public async Task JoinPractice(string practiceId) =>
            await Groups.AddToGroupAsync(Context.ConnectionId, $"practice-{practiceId}");

        public override async Task OnConnectedAsync()
        {
            if (Context.UserIdentifier is string uid)
                await Groups.AddToGroupAsync(Context.ConnectionId, $"user-{uid}");
            await base.OnConnectedAsync();
        }
    }

    [Microsoft.AspNetCore.Authorization.Authorize]
    public class ExamHub : Hub
    {
        public async Task JoinExamRoom(string noteId) =>
            await Groups.AddToGroupAsync(Context.ConnectionId, $"exam-{noteId}");

        public async Task BroadcastFieldUpdate(string noteId, string field, string value) =>
            await Clients.GroupExcept($"exam-{noteId}", Context.ConnectionId)
                .SendAsync("FieldUpdated", new { noteId, field, value, ts = DateTime.UtcNow });

        public async Task BroadcastAINote(string noteId, string aiNote) =>
            await Clients.Group($"exam-{noteId}")
                .SendAsync("AINoteDone", new { noteId, aiNote });
    }
}
