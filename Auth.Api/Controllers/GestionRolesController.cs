using Auth.Api.Data;
using Auth.Api.DTOs;
using Auth.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace Auth.Api.Controllers
{
    [ApiController]
    [Route("api/admin/usuarios")]
    [Authorize(Roles = "Administrador")]
    public class GestionRolesController : ControllerBase
    {
        private readonly UserManager<UsuarioAuth> _userManager;
        private readonly AuthDbContext _context;

        public GestionRolesController(
            UserManager<UsuarioAuth> userManager,
            AuthDbContext context)
        {
            _userManager = userManager;
            _context = context;
        }

        [HttpPut("{id}/rol")]
        public async Task<IActionResult> CambiarRol(
            string id,
            [FromBody] CambiarRolDto datos)
        {
           

            string? administradorId =
                User.FindFirst("sub")?.Value;

            var administrador = administradorId == null
                ? null
                : await _userManager.FindByIdAsync(administradorId);

            if (administrador == null ||
                !administrador.Activo ||
                !await _userManager.IsInRoleAsync(
                    administrador, "Administrador"))
            {
                return Forbid();
            }

            

            if (administradorId == id && datos.Rol == "Cliente")
            {
                return Conflict(new
                {
                    mensaje = "No puedes quitarte tu propio rol administrador."
                });
            }

            await using var transaccion =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable);

            var usuario = await _userManager.FindByIdAsync(id);

            if (usuario == null)
                return NotFound(new
                {
                    mensaje = "Usuario no encontrado."
                });

            var rolesActuales =
                await _userManager.GetRolesAsync(usuario);



            if (usuario.Activo &&
                rolesActuales.Contains("Administrador") &&
                datos.Rol == "Cliente")
            {
                var idRolAdmin = await _context.Roles
                    .Where(r => r.NormalizedName == "ADMINISTRADOR")
                    .Select(r => r.Id)
                    .SingleAsync();

                int administradoresActivos =
                    await (
                        from relacion in _context.UserRoles
                        join cuenta in _context.Users
                            on relacion.UserId equals cuenta.Id
                        where relacion.RoleId == idRolAdmin
                            && cuenta.Activo
                        select cuenta.Id
                    ).CountAsync();

                if (administradoresActivos <= 1)
                    return Conflict(new
                    {
                        mensaje = "No se puede quitar el rol al ultimo administrador activo."
                    });
            }



            if (!rolesActuales.Contains(datos.Rol))
            {
                var asignacion = await _userManager
                    .AddToRoleAsync(usuario, datos.Rol);

                if (!asignacion.Succeeded)
                    return StatusCode(500, new
                    {
                        mensaje = "No se pudo asignar el rol."
                    });
            }



            var rolesAQuitar = rolesActuales
                .Where(r => r != datos.Rol)
                .ToArray();

            if (rolesAQuitar.Length > 0)
            {
                var eliminacion = await _userManager
                    .RemoveFromRolesAsync(
                        usuario, rolesAQuitar);

                if (!eliminacion.Succeeded)
                    return StatusCode(500, new
                    {
                        mensaje = "No se pudo completar el cambio de rol."
                    });
            }

 

            var seguridad = await _userManager
                .UpdateSecurityStampAsync(usuario);

            if (!seguridad.Succeeded)
                return StatusCode(500, new
                {
                    mensaje = "No se pudo actualizar la seguridad."
                });



            await transaccion.CommitAsync();



            return Ok(new
            {
                mensaje = "Rol actualizado correctamente.",
                usuarioId = usuario.Id,
                nuevoRol = datos.Rol
            });
        }
    }
}
