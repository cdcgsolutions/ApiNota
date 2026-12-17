using API1.Common;
using API1.DTOs;
using API1.DTOs.app;
using API1.RN.app;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API1.Controllers.app
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class NotaController : ControllerBase
    {
        private readonly NotasRN _notasRN;

        public NotaController(NotasRN notasRN)
        {
            _notasRN = notasRN;
        }

        [HttpGet("PaginadoAndBuscador")]
        [ProducesResponseType(typeof(Result<ResponseListDTO<NotaDTO>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetPaginado(
            [FromQuery] int pageNumber = 1,
            [FromQuery] int pageSize = 20,
            [FromQuery] string? vista = "all",
            [FromQuery] string? q = null,
            CancellationToken c = default) =>
            (await _notasRN.GetPaginadoAsync(User, pageNumber, pageSize, vista, q, c)).ToResult();

        [HttpGet("{id:int}")]
        [ProducesResponseType(typeof(Result<NotaDTO>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<NotaDTO>), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetById(int id) =>
            (await _notasRN.GetByIdAsync(User, id)).ToResult();

        [HttpPost("Creacion")]
        [ProducesResponseType(typeof(Result<NotaDTO>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<NotaDTO>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Crear([FromBody] NotaCrearEditarDTO dto) =>
            (await _notasRN.CrearAsync(User, dto)).ToResult();

        [HttpPut("Edicion")]
        [ProducesResponseType(typeof(Result<NotaDTO>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<NotaDTO>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Editar([FromBody] NotaCrearEditarDTO dto) =>
            (await _notasRN.EditarAsync(User, dto)).ToResult();

        [HttpPut("AccionRapida")]
        [ProducesResponseType(typeof(Result<NotaDTO>), StatusCodes.Status200OK)]
        public async Task<IActionResult> AccionRapida([FromBody] NotaAccionRapidaDTO dto) =>
            (await _notasRN.AccionRapidaAsync(User, dto)).ToResult();

        [HttpDelete("{id:int}")]
        [ProducesResponseType(typeof(Result<object>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<object>), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> DarDeBaja(int id) =>
            (await _notasRN.DarDeBajaAsync(User, id)).ToResult();
    }
}
