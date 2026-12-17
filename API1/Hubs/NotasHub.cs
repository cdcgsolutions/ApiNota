using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using System.Security.Claims;

namespace API1.Hubs
{
    [Authorize]
    public class NotasHub : Hub
    {
        public static string GrupoUsuario(int usuarioId) => $"user-{usuarioId}";

        public override async Task OnConnectedAsync()
        {
            var idStr = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (int.TryParse(idStr, out int userId))
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, GrupoUsuario(userId));
            }
            await base.OnConnectedAsync();
        }
    }
}
