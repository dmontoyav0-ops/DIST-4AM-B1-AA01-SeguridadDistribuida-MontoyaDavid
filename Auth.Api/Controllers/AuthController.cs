using Auth.Api.Services;
using Auth.Api.DTOs;
using Auth.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.Net.Http.Json;

namespace Auth.Api.Controllers
{
    [Route("api/auth")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly UserManager<UsuarioAuth> _userManager;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IConfiguration _config;
        private readonly NotificacionesService _notificaciones;

        public AuthController(
            UserManager<UsuarioAuth> userManager,
            IHttpClientFactory httpClientFactory,
            IConfiguration config,
            NotificacionesService notificaciones)
        {
            _userManager = userManager;
            _httpClientFactory = httpClientFactory;
            _config = config;
            _notificaciones = notificaciones;
        }

        [HttpPost("register")]
        public async Task<IActionResult> Registrar(
            [FromBody] RegistroDto datos)
        {
           
            string? clave = _config["SeguridadInterna:ApiKey"];

            if (string.IsNullOrWhiteSpace(clave))
                return StatusCode(503, new
                {
                    mensaje = "Servicio interno sin configurar."
                });

            
            string correo = datos.Correo.Trim();

            var existente = await _userManager
                .FindByEmailAsync(correo);

            if (existente != null)
                return BadRequest(new
                {
                    mensaje = "El correo ya está registrado."
                });

          
            var usuario = new UsuarioAuth
            {
                UserName = correo,
                Email = correo,
                Activo = false
            };

            var resultado = await _userManager.CreateAsync(
                usuario, datos.Password);

            if (!resultado.Succeeded)
                return BadRequest(new
                {
                    mensaje = "No se pudo crear la cuenta.",
                    errores = resultado.Errors.Select(
                        e => e.Description)
                });
            var resultadoRol = await _userManager
                .AddToRoleAsync(usuario, "Cliente");

            if (!resultadoRol.Succeeded)
            {
                await _userManager.DeleteAsync(usuario);

                return StatusCode(500, new
                {
                    mensaje = "No se pudo asignar el rol."
                });
            }
            var cliente = _httpClientFactory
                .CreateClient("UsuariosApi");

            var perfil = new
            {
                usuarioId = usuario.Id,
                nombreCompleto = datos.NombreCompleto,
                telefono = datos.Telefono,
                ciudad = datos.Ciudad
            };

            using var peticion = new HttpRequestMessage(
                HttpMethod.Post,
                "api/usuarios/interno/perfiles");

            peticion.Headers.Add("X-Service-Key", clave);
            peticion.Content = JsonContent.Create(perfil);

            try
            {
                using var respuesta = await cliente.SendAsync(
                    peticion);

                if (!respuesta.IsSuccessStatusCode)
                    return StatusCode(503, new
                    {
                        mensaje = "No se pudo crear el perfil. " +
                                  "La cuenta permanece inactiva."
                    });
            }
            catch (TaskCanceledException)
            {
                return StatusCode(503, new
                {
                    mensaje = "Tiempo de espera agotado. " +
                              "La cuenta permanece inactiva."
                });
            }
            catch (HttpRequestException)
            {
                return StatusCode(503, new
                {
                    mensaje = "Usuarios.Api no está disponible. " +
                              "La cuenta permanece inactiva."
                });
            }

            usuario.Activo = true;

            var activacion = await _userManager
                .UpdateAsync(usuario);

            if (!activacion.Succeeded)
                return StatusCode(503, new
                {
                    mensaje = "El perfil se creó, pero no " +
                              "se pudo confirmar la activación."
                });




            bool correoEnviado =
                await _notificaciones.EnviarBienvenidaAsync(
                    usuario.Id,
                    usuario.Email!);

            return StatusCode(201, new
            {
                mensaje = "Cuenta y perfil creados correctamente.",
                usuarioId = usuario.Id,
                rol = "Cliente",
                correoEnviado = correoEnviado
            });

        }
    }
}
