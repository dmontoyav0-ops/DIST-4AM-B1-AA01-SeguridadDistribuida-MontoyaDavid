using Auth.Api.DTOs;
using Auth.Api.Models;
using Auth.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using System.Text;

namespace Auth.Api.Controllers
{
    [ApiController]
    [Route("api/auth")]
    public class RecuperacionController : ControllerBase
    {
        private readonly UserManager<UsuarioAuth> _usuarios;
        private readonly NotificacionesService _notificaciones;
        private readonly IConfiguration _config;

        public RecuperacionController(
            UserManager<UsuarioAuth> usuarios,
            NotificacionesService notificaciones,
            IConfiguration config)
        {
            _usuarios = usuarios;
            _notificaciones = notificaciones;
            _config = config;
        }

        [AllowAnonymous]
        [HttpPost("solicitar-recuperacion")]
        public async Task<IActionResult> SolicitarRecuperacion(
            [FromBody] SolicitarRecuperacionDto datos)
        {
            const string mensajeGenerico =
                "Si la cuenta existe y esta habilitada, " +
                "recibiras un enlace para recuperar tu contraseña.";

            string? direccion = _config["Enlaces:AuthPublica"];

            if (!Uri.TryCreate(
                    direccion, UriKind.Absolute, out var baseUri) ||
                baseUri.Scheme != Uri.UriSchemeHttps)
            {
                return StatusCode(503, new
                {
                    mensaje = "Servicio de recuperacion no configurado."
                });
            }

            var usuario = await _usuarios.FindByEmailAsync(
                datos.Correo.Trim());

            if (usuario == null ||
                !usuario.Activo ||
                string.IsNullOrWhiteSpace(usuario.Email))
            {
                return Ok(new { mensaje = mensajeGenerico });
            }


            string token = await _usuarios
                .GeneratePasswordResetTokenAsync(usuario);



            string tokenUrl = WebEncoders.Base64UrlEncode(
                Encoding.UTF8.GetBytes(token));



            string destino =
                "api/auth/restablecer" +
                "#correo=" +
                Uri.EscapeDataString(usuario.Email) +
                "&token=" +
                Uri.EscapeDataString(tokenUrl);

            string enlace =
                new Uri(baseUri, destino).ToString();



            await _notificaciones.EnviarRecuperacionAsync(
                usuario.Id,
                usuario.Email,
                enlace);

            return Ok(new { mensaje = mensajeGenerico });
        }

        [AllowAnonymous]
        [HttpGet("restablecer")]
        public IActionResult Formulario()
        {
            Response.Headers["Cache-Control"] = "no-store";
            Response.Headers["Referrer-Policy"] = "no-referrer";
            Response.Headers["X-Content-Type-Options"] = "nosniff";

            return Content(PaginaHtml, "text/html; charset=utf-8");
        }


        [AllowAnonymous]
        [HttpPost("restablecer")]
        public async Task<IActionResult> RestablecerPassword(
            [FromBody] RestablecerPasswordDto datos)
        {
            var usuario = await _usuarios.FindByEmailAsync(
                datos.Correo.Trim());

            if (usuario == null || !usuario.Activo)
                return BadRequest(new
                {
                    mensaje = "Enlace invalido o caducado."
                });

            string tokenOriginal;

            try
            {
                byte[] bytes = WebEncoders.Base64UrlDecode(
                    datos.Token);

                tokenOriginal = Encoding.UTF8.GetString(bytes);
            }
            catch (FormatException)
            {
                return BadRequest(new
                {
                    mensaje = "Enlace invalido o caducado."
                });
            }
            catch (ArgumentException)
            {
                return BadRequest(new
                {
                    mensaje = "Enlace invalido o caducado."
                });
            }

            var resultado = await _usuarios.ResetPasswordAsync(
                usuario,
                tokenOriginal,
                datos.NuevaPassword);

            if (!resultado.Succeeded)
            {
                if (resultado.Errors.Any(
                    e => e.Code == "InvalidToken"))
                {
                    return BadRequest(new
                    {
                        mensaje = "Enlace invalido, utilizado o caducado."
                    });
                }

                return BadRequest(new
                {
                    mensaje = "La contraseña no cumple los requisitos.",
                    errores = resultado.Errors
                        .Select(e => e.Description)
                });
            }

            return Ok(new
            {
                mensaje = "Contraseña actualizada correctamente. " +
                          "Ya puedes iniciar sesion."
            });
        }


        private const string PaginaHtml = """
        <!DOCTYPE html>
        <html lang="es">
        <head>
            <meta charset="UTF-8">
            <meta name="viewport"
                  content="width=device-width, initial-scale=1">
            <title>Recuperar contraseña</title>
            <style>
                body {
                    font-family: Arial, sans-serif;
                    max-width: 440px;
                    margin: 70px auto;
                    padding: 20px;
                }
                input, button {
                    display: block;
                    box-sizing: border-box;
                    width: 100%;
                    padding: 12px;
                    margin: 12px 0;
                }
                button { cursor: pointer; }
            </style>
        </head>
        <body>
            <h2>Restablecer contraseña</h2>
            <p>SeguridadDistribuida - AA01</p>

            <form id="formulario">
                <input id="nueva"
                       type="password"
                       placeholder="Contraseña nueva"
                       minlength="10"
                       autocomplete="new-password"
                       required>

                <input id="confirmar"
                       type="password"
                       placeholder="Confirmar contraseña"
                       minlength="10"
                       autocomplete="new-password"
                       required>

                <button type="submit">Cambiar contraseña</button>
            </form>

            <p id="estado" role="status"></p>

            <script>
                const parametros = new URLSearchParams(
                    location.hash.substring(1));

                const correo = parametros.get("correo");
                const token = parametros.get("token");
                const estado = document.getElementById("estado");
                const formulario =
                    document.getElementById("formulario");

                if (!correo || !token) {
                    formulario.hidden = true;
                    estado.textContent =
                        "Enlace de recuperacion incompleto.";
                }

                formulario.addEventListener("submit", async (e) => {
                    e.preventDefault();

                    const nuevaPassword =
                        document.getElementById("nueva").value;

                    const confirmarPassword =
                        document.getElementById("confirmar").value;

                    if (nuevaPassword !== confirmarPassword) {
                        estado.textContent =
                            "Las contraseñas no coinciden.";
                        return;
                    }

                    estado.textContent = "Procesando...";

                    try {
                        const respuesta = await fetch(
                            "/api/auth/restablecer",
                            {
                                method: "POST",
                                headers: {
                                    "Content-Type": "application/json"
                                },
                                body: JSON.stringify({
                                    correo,
                                    token,
                                    nuevaPassword,
                                    confirmarPassword
                                })
                            });

                        const datos = await respuesta.json();

                        estado.textContent =
                            datos.mensaje ||
                            "No se pudo completar la solicitud.";

                        if (respuesta.ok) {
                            formulario.hidden = true;
                            history.replaceState(
                                null, "", location.pathname);
                        }
                    }
                    catch {
                        estado.textContent =
                            "No se pudo conectar con Auth.Api.";
                    }
                });
            </script>
        </body>
        </html>
        """;
    }
}
