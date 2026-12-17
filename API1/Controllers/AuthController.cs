using API1.Common;
using API1.DTOs;
using API1.RN;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API1.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly AuthRN _authRN;

        public AuthController(AuthRN authRN)
        {
            _authRN = authRN;
        }

        [HttpPost("Login")]
        [ProducesResponseType(typeof(Result<AuthResponseDTO>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<AuthResponseDTO>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Login([FromBody] LoginRequestDTO request) =>
            (await _authRN.LoginAsync(request)).ToResult();

        [HttpGet("Me")]
        [Authorize]
        [ProducesResponseType(typeof(Result<UserProfileDTO>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<UserProfileDTO>), StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> GetProfile() =>
            (await _authRN.GetProfileAsync(User)).ToResult();
    }
}
