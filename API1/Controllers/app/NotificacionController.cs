using API1.Common;
using API1.DTOs.app;
using API1.RN.app;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API1.Controllers.app
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class NotificacionController : ControllerBase
    {
        private readonly NotificacionRN _notificacionRN;

        public NotificacionController(NotificacionRN notificacionRN)
        {
            _notificacionRN = notificacionRN;
        }

        [HttpGet("VapidPublicKey")]
        [ProducesResponseType(typeof(Result<VapidKeyResponseDTO>), StatusCodes.Status200OK)]
        public IActionResult GetVapidPublicKey() =>
            _notificacionRN.GetVapidPublicKey().ToResult();

        [HttpPost("Suscribir")]
        [ProducesResponseType(typeof(Result<DispositivoPushDTO>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Suscribir([FromBody] PushSuscribirDTO dto) =>
            (await _notificacionRN.SuscribirAsync(User, dto)).ToResult();

        [HttpGet("MisDispositivos")]
        [ProducesResponseType(typeof(Result<List<DispositivoPushDTO>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> MisDispositivos() =>
            (await _notificacionRN.GetMisDispositivosAsync(User)).ToResult();

        [HttpDelete("{id:int}")]
        [ProducesResponseType(typeof(Result<object>), StatusCodes.Status200OK)]
        public async Task<IActionResult> DarDeBaja(int id) =>
            (await _notificacionRN.EliminarDispositivoAsync(User, id)).ToResult();
    }
}
