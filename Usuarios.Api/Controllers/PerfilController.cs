using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Usuarios.Api.Data;
using Usuarios.Api.DTOs;

namespace Usuarios.Api.Controllers
{
    [Route("api/usuarios")]
    [ApiController]
    [Authorize]
    public class PerfilController : ControllerBase
    {
        private readonly UsuariosContext _context;

        public PerfilController(UsuariosContext context)
        {
            _context = context;
        }
        [HttpGet("me")]
        public async Task<IActionResult> MiPerfil()
        {
            string? usuarioId =
                User.FindFirst("sub")?.Value;

            if (string.IsNullOrWhiteSpace(usuarioId))
                return Unauthorized();

            var perfil = await _context.Perfiles
                .AsNoTracking()
                .Where(p => p.UsuarioId == usuarioId)
                .Select(p => new
                {
                    p.IdPerfil,
                    p.UsuarioId,
                    p.NombreCompleto,
                    p.Telefono,
                    p.Ciudad
                })
                .FirstOrDefaultAsync();

            if (perfil == null)
                return NotFound(new
                {
                    mensaje = "Perfil no encontrado."
                });

            return Ok(perfil);
        }


        [HttpPut("me")]
        public async Task<IActionResult> ActualizarMiPerfil(
            [FromBody] EditarPerfilDto datos)
        {
            string? usuarioId =
                User.FindFirst("sub")?.Value;

            if (string.IsNullOrWhiteSpace(usuarioId))
                return Unauthorized();

            var perfil = await _context.Perfiles
                .FirstOrDefaultAsync(
                    p => p.UsuarioId == usuarioId);

            if (perfil == null)
                return NotFound(new
                {
                    mensaje = "Perfil no encontrado."
                });

            if (string.IsNullOrWhiteSpace(datos.NombreCompleto))
                return BadRequest(new
                {
                    mensaje = "El nombre es obligatorio."
                });

            perfil.NombreCompleto =
                datos.NombreCompleto.Trim();

            perfil.Telefono =
                string.IsNullOrWhiteSpace(datos.Telefono)
                    ? null
                    : datos.Telefono.Trim();

            perfil.Ciudad =
                string.IsNullOrWhiteSpace(datos.Ciudad)
                    ? null
                    : datos.Ciudad.Trim();

            await _context.SaveChangesAsync();
            return Ok(new
            {
                mensaje = "Perfil actualizado correctamente.",
                perfil = new
                {
                    perfil.IdPerfil,
                    perfil.UsuarioId,
                    perfil.NombreCompleto,
                    perfil.Telefono,
                    perfil.Ciudad
                }
            });
        }
    }
}
