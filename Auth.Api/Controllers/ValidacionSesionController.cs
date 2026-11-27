using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Cryptography;
using System.Text;

namespace Auth.Api.Controllers
{
    [ApiController]
    [Route("api/auth/interno")]
    [Authorize]
    public class ValidacionSesionController : ControllerBase
    {
        private readonly IConfiguration _config;

        public ValidacionSesionController(IConfiguration config)
        {
            _config = config;
        }

        [HttpGet("validar-sesion")]
        public IActionResult ValidarSesion(
            [FromHeader(Name = "X-Service-Key")] string? clave)
        {
            var esperada = _config["SeguridadInterna:ApiKey"];

            if (string.IsNullOrWhiteSpace(esperada))
                return StatusCode(503);

            if (string.IsNullOrWhiteSpace(clave))
                return Unauthorized();

            byte[] recibida = Encoding.UTF8.GetBytes(clave);
            byte[] correcta = Encoding.UTF8.GetBytes(esperada);

            if (recibida.Length != correcta.Length ||
                !CryptographicOperations.FixedTimeEquals(
                    recibida, correcta))
            {
                return Unauthorized();
            }


            return NoContent();
        }
    }
}
