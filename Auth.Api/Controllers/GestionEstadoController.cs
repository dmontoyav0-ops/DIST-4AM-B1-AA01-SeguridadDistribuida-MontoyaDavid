using Auth.Api.Data;
using Auth.Api.DTOs;
using Auth.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Data;
using System.Net;

namespace Auth.Api.Controllers
{
    [ApiController]
    [Route("api/admin/usuarios")]
    [Authorize(Roles = "Administrador")]
    public class GestionEstadoController : ControllerBase
    {
        private readonly UserManager<UsuarioAuth> _usuarios;
        private readonly AuthDbContext _context;
        private readonly IHttpClientFactory _http;
        private readonly IConfiguration _config;

        public GestionEstadoController(
            UserManager<UsuarioAuth> usuarios,
            AuthDbContext context,
            IHttpClientFactory http,
            IConfiguration config)
        {
            _usuarios = usuarios;
            _context = context;
            _http = http;
            _config = config;
        }

        [HttpPut("{id}/estado")]
        public async Task<IActionResult> CambiarEstado(
            string id,
            [FromBody] CambiarEstadoDto datos)
        {
            

            string? adminId = User.FindFirst("sub")?.Value;

            var admin = adminId == null
                ? null
                : await _usuarios.FindByIdAsync(adminId);

            if (admin == null ||
                !admin.Activo ||
                !await _usuarios.IsInRoleAsync(
                    admin, "Administrador"))
                return Forbid();

            bool activar = datos.Activo!.Value;

            if (adminId == id && !activar)
                return Conflict(
                    "No puedes desactivar tu propia cuenta.");

            var usuario = await _usuarios.FindByIdAsync(id);

            if (usuario == null)
                return NotFound("Usuario no encontrado.");

            

            if (activar && !usuario.Activo)
            {
                string? clave =
                    _config["SeguridadInterna:ApiKey"];

                if (string.IsNullOrWhiteSpace(clave))
                    return StatusCode(503,
                        "Servicio interno no configurado.");

                var cliente = _http.CreateClient("UsuariosApi");

                using var peticion = new HttpRequestMessage(
                    HttpMethod.Get,
                    "api/usuarios/interno/perfiles/" +
                    Uri.EscapeDataString(id));

                peticion.Headers.Add("X-Service-Key", clave);

                try
                {
                    using var respuesta =
                        await cliente.SendAsync(peticion);

                    if (respuesta.StatusCode ==
                        HttpStatusCode.NotFound)
                        return Conflict(
                            "No se puede activar: falta el perfil.");

                    if (!respuesta.IsSuccessStatusCode)
                        return StatusCode(503,
                            "No se pudo verificar el perfil.");
                }
                catch (HttpRequestException)
                {
                    return StatusCode(503,
                        "Usuarios.Api no esta disponible.");
                }
                catch (TaskCanceledException)
                {
                    return StatusCode(503,
                        "Tiempo de espera agotado.");
                }
            }

            //
            await using var transaccion =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable);

            usuario = await _usuarios.FindByIdAsync(id);

            if (usuario == null)
                return NotFound();

            if (!activar && usuario.Activo &&
                await _usuarios.IsInRoleAsync(
                    usuario, "Administrador"))
            {
                var rolId = await _context.Roles
                    .Where(r =>
                        r.NormalizedName == "ADMINISTRADOR")
                    .Select(r => r.Id)
                    .SingleAsync();

                int total = await (
                    from ur in _context.UserRoles
                    join u in _context.Users
                        on ur.UserId equals u.Id
                    where ur.RoleId == rolId && u.Activo
                    select u.Id
                ).CountAsync();

                if (total <= 1)
                    return Conflict(
                        "No se puede desactivar al ultimo administrador activo.");
            }


            usuario.Activo = activar;

            var resultado = await _usuarios.UpdateAsync(usuario);

            if (!resultado.Succeeded)
                return StatusCode(500,
                    "No se pudo actualizar la cuenta.");

       

            var seguridad =
                await _usuarios.UpdateSecurityStampAsync(usuario);

            if (!seguridad.Succeeded)
                return StatusCode(500,
                    "No se pudo actualizar la seguridad.");

            await transaccion.CommitAsync();

        

            return Ok(new
            {
                mensaje = "Estado actualizado correctamente.",
                usuarioId = usuario.Id,
                activo = usuario.Activo
            });
        }
    }
}
