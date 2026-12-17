using API1.Common;
using API1.DTOs;
using API1.DTOs.app;
using API1.RN.app;
using Fido2NetLib;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API1.Controllers.app
{
    [Route("api/[controller]")]
    [ApiController]
    public class BiometriaController : ControllerBase
    {
        private readonly BiometriaRN _biometriaRN;

        public BiometriaController(BiometriaRN biometriaRN)
        {
            _biometriaRN = biometriaRN;
        }

        [HttpPost("RegistrarOpciones")]
        [Authorize]
        [ProducesResponseType(typeof(Result<CredentialCreateOptions>), StatusCodes.Status200OK)]
        public async Task<IActionResult> RegistrarOpciones() =>
            (await _biometriaRN.ObtenerOpcionesRegistroAsync(User)).ToResult();

        [HttpPost("RegistrarConfirmar")]
        [Authorize]
        [ProducesResponseType(typeof(Result<DispositivoBiometricoDTO>), StatusCodes.Status200OK)]
        public async Task<IActionResult> RegistrarConfirmar([FromBody] BiometriaRegistrarConfirmarDTO dto) =>
            (await _biometriaRN.ConfirmarRegistroAsync(User, dto)).ToResult();

        [HttpGet("MisDispositivos")]
        [Authorize]
        [ProducesResponseType(typeof(Result<List<DispositivoBiometricoDTO>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> MisDispositivos() =>
            (await _biometriaRN.GetMisDispositivosAsync(User)).ToResult();

        [HttpDelete("{id:int}")]
        [Authorize]
        [ProducesResponseType(typeof(Result<object>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<object>), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Desactivar(int id) =>
            (await _biometriaRN.DesactivarDispositivoAsync(User, id)).ToResult();

        [HttpPost("LoginOpciones")]
        [AllowAnonymous]
        [ProducesResponseType(typeof(Result<BiometriaLoginOpcionesResponseDTO>), StatusCodes.Status200OK)]
        public async Task<IActionResult> LoginOpciones([FromBody] BiometriaLoginOpcionesDTO dto) =>
            (await _biometriaRN.ObtenerOpcionesLoginAsync(dto)).ToResult();

        [HttpPost("LoginConfirmar")]
        [AllowAnonymous]
        [ProducesResponseType(typeof(Result<AuthResponseDTO>), StatusCodes.Status200OK)]
        public async Task<IActionResult> LoginConfirmar([FromBody] BiometriaLoginConfirmarDTO dto) =>
            (await _biometriaRN.ConfirmarLoginAsync(dto)).ToResult();
    }
}
