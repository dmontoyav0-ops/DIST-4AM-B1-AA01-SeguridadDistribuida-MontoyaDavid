
using Auth.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Auth.Api.Controllers
{
    [ApiController]
    [Route("api/admin")]
    [Authorize(Roles = "Administrador")]
    public class AdministracionController : ControllerBase
    {
        private readonly UserManager<UsuarioAuth> _userManager;

        public AdministracionController(
            UserManager<UsuarioAuth> userManager)
        {
            _userManager = userManager;
        }

        [HttpGet("usuarios")]
        public async Task<IActionResult> ListarUsuarios()
        {
            var usuarios = await _userManager.Users
                .AsNoTracking()
                .Select(u => new
                {
                    u.Id,
                    u.Email,
                    u.Activo
                })
                .ToListAsync();

            var resultado = new List<object>();

            foreach (var usuario in usuarios)
            {
                var cuenta = await _userManager
                    .FindByIdAsync(usuario.Id);

                if (cuenta == null)
                    continue;

                var roles = await _userManager
                    .GetRolesAsync(cuenta);

                resultado.Add(new
                {
                    usuario.Id,
                    usuario.Email,
                    usuario.Activo,
                    Roles = roles
                });
            }

            return Ok(resultado);
        }
    }
}
