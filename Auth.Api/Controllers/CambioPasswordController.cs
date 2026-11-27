
using Auth.Api.DTOs;
using Auth.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Auth.Api.Controllers
{
    [ApiController]
    [Route("api/auth")]
    [Authorize]
    public class CambioPasswordController : ControllerBase
    {
        private readonly UserManager<UsuarioAuth> _usuarios;

        public CambioPasswordController(
            UserManager<UsuarioAuth> usuarios)
        {
            _usuarios = usuarios;
        }

        [HttpPut("cambiar-password")]
        public async Task<IActionResult> CambiarPassword(
            [FromBody] CambiarPasswordDto datos)
        {
            string? usuarioId =
                User.FindFirst("sub")?.Value;

            if (string.IsNullOrWhiteSpace(usuarioId))
                return Unauthorized();

            var usuario = await _usuarios.FindByIdAsync(
                usuarioId);

            if (usuario == null || !usuario.Activo)
                return Unauthorized();

            bool tienePassword =
                await _usuarios.HasPasswordAsync(usuario);

            if (!tienePassword)
                return Conflict(new
                {
                    mensaje = "La cuenta no tiene contraseña local."
                });

            var resultado = await _usuarios.ChangePasswordAsync(
                usuario,
                datos.PasswordActual,
                datos.NuevaPassword);

            if (!resultado.Succeeded)
            {
                if (resultado.Errors.Any(
                    e => e.Code == "PasswordMismatch"))
                {
                    return BadRequest(new
                    {
                        mensaje = "La contraseña actual es incorrecta."
                    });
                }

                return BadRequest(new
                {
                    mensaje = "No se pudo cambiar la contraseña.",
                    errores = resultado.Errors
                        .Select(e => e.Description)
                });
            }

            return Ok(new
            {
                mensaje = "Contraseña modificada correctamente. Inicia sesión nuevamente."
            });
        }
    }
}
