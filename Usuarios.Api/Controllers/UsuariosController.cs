using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Usuarios.Api.Data;
using Usuarios.Api.DTOs;
using Usuarios.Api.Models;
using System.Security.Cryptography;
using System.Text;

namespace Usuarios.Api.Controllers
{
    [Route("api/usuarios")]
    [ApiController]
    public class UsuariosController : ControllerBase
    {
        private readonly UsuariosContext _context;
        private readonly IConfiguration _config;

        public UsuariosController(
            UsuariosContext context,
            IConfiguration config)
        {
            _context = context;
            _config = config;
        }

        [HttpPost("interno/perfiles")]
        public async Task<IActionResult> CrearPerfil(
            [FromBody] CrearPerfilDto datos,
            [FromHeader(Name = "X-Service-Key")] string? clave)
        {
            string? claveEsperada =
                _config["SeguridadInterna:ApiKey"];

            if (string.IsNullOrWhiteSpace(claveEsperada))
                return StatusCode(503,
                    "Servicio interno sin configurar.");

            if (!ClaveValida(clave, claveEsperada))
                return Unauthorized();

            bool existe = await _context.Perfiles.AnyAsync(
                p => p.UsuarioId == datos.UsuarioId);

            if (existe)
                return Conflict("El perfil ya existe.");

            var perfil = new Perfil
            {
                UsuarioId = datos.UsuarioId,
                NombreCompleto = datos.NombreCompleto,
                Telefono = datos.Telefono,
                Ciudad = datos.Ciudad
            };

            _context.Perfiles.Add(perfil);

            await _context.SaveChangesAsync();

            return StatusCode(201, new
            {
                mensaje = "Perfil creado correctamente",
                perfil.IdPerfil,
                perfil.UsuarioId
            });
        }

        [HttpGet("interno/perfiles/{usuarioId}")]
        public async Task<IActionResult> VerificarPerfil(
            string usuarioId,
            [FromHeader(Name = "X-Service-Key")] string? clave)
        {
            string? esperada =
                _config["SeguridadInterna:ApiKey"];

            if (string.IsNullOrWhiteSpace(esperada))
                return StatusCode(503, "Servicio no configurado.");

            if (!ClaveValida(clave, esperada))
                return Unauthorized();

            bool existe = await _context.Perfiles
                .AnyAsync(p => p.UsuarioId == usuarioId);

            if (!existe)
                return NotFound();

            return Ok(new { existe = true });
        }

        private static bool ClaveValida(
            string? recibida, string esperada)
        {
            if (string.IsNullOrEmpty(recibida))
                return false;

            byte[] a = Encoding.UTF8.GetBytes(recibida);
            byte[] b = Encoding.UTF8.GetBytes(esperada);

            return a.Length == b.Length &&
                CryptographicOperations.FixedTimeEquals(a, b);
        }
    }
}
