using Auth.Api.DTOs;
using Auth.Api.Models;
using Google.Apis.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.Net;
using System.Security.Claims;

namespace Auth.Api.Controllers
{
    [ApiController]
    [Route("api/auth/google")]
    public class VinculacionGoogleController : ControllerBase
    {
        private readonly UserManager<UsuarioAuth> _usuarios;
        private readonly IConfiguration _config;

        public VinculacionGoogleController(
            UserManager<UsuarioAuth> usuarios,
            IConfiguration config)
        {
            _usuarios = usuarios;
            _config = config;
        }

        [AllowAnonymous]
        [HttpGet("vincular")]
        public IActionResult PaginaVincular()
        {
            string? clientId = _config["Google:ClientId"];

            if (string.IsNullOrWhiteSpace(clientId))
                return StatusCode(503, new
                {
                    mensaje = "Google no configurado."
                });

            Response.Headers["Cache-Control"] = "no-store";
            Response.Headers["Referrer-Policy"] = "no-referrer";

            string clientIdSeguro =
                WebUtility.HtmlEncode(clientId);

            string html = $$"""
            <!DOCTYPE html>
            <html lang="es">
            <head>
                <meta charset="UTF-8">
                <meta name="viewport"
                      content="width=device-width, initial-scale=1">
                <title>Vincular Google</title>
                <script src="https://accounts.google.com/gsi/client"
                        defer></script>
            </head>
            <body style="font-family:Arial;
                         max-width:480px;
                         margin:60px auto;
                         padding:20px">

                <h2>Vincular cuenta Google</h2>

                <p>Primero inicia sesión en Auth.Api y obtén
                   un JWT local actualizado.</p>

                <label>JWT local</label>
                <input id="jwt"
                       type="password"
                       autocomplete="off"
                       style="display:block;width:100%;
                              padding:10px;margin:10px 0">

                <label>Contraseña actual de Auth.Api</label>
                <input id="password"
                       type="password"
                       autocomplete="current-password"
                       style="display:block;width:100%;
                              padding:10px;margin:10px 0">

                <div id="googleButton"
                     style="margin-top:20px"></div>

                <p id="estado" role="status"></p>

                <script>
                    window.addEventListener("load", () => {
                        const estado =
                            document.getElementById("estado");

                        google.accounts.id.initialize({
                            client_id: "{{clientIdSeguro}}",
                            callback: async (respuestaGoogle) => {
                                const jwt =
                                    document.getElementById("jwt")
                                        .value.trim();

                                const passwordActual =
                                    document.getElementById("password")
                                        .value;

                                if (!jwt || !passwordActual) {
                                    estado.textContent =
                                        "Completa el JWT y tu contraseña local.";
                                    return;
                                }

                                try {
                                    const respuesta = await fetch(
                                        "/api/auth/google/vincular",
                                        {
                                            method: "POST",
                                            headers: {
                                                "Content-Type":
                                                    "application/json",
                                                "Authorization":
                                                    "Bearer " + jwt
                                            },
                                            body: JSON.stringify({
                                                credential:
                                                    respuestaGoogle.credential,
                                                passwordActual
                                            })
                                        });

                                    const datos =
                                        await respuesta.json();

                                    estado.textContent =
                                        datos.mensaje ||
                                        "No se pudo vincular Google.";
                                }
                                catch {
                                    estado.textContent =
                                        "Error de conexion con Auth.Api.";
                                }
                            }
                        });

                        google.accounts.id.renderButton(
                            document.getElementById("googleButton"),
                            {
                                theme: "outline",
                                size: "large"
                            });
                    });
                </script>
            </body>
            </html>
            """;

            return Content(html, "text/html; charset=utf-8");
        }

        [Authorize]
        [HttpPost("vincular")]
        public async Task<IActionResult> Vincular(
            [FromBody] VincularGoogleDto datos)
        {
            string? usuarioId =
                User.FindFirst("sub")?.Value;

            if (string.IsNullOrWhiteSpace(usuarioId))
                return Unauthorized();

            var usuario = await _usuarios.FindByIdAsync(
                usuarioId);

            if (usuario == null || !usuario.Activo)
                return Unauthorized();

            if (!await _usuarios.HasPasswordAsync(usuario))
                return Conflict(new
                {
                    mensaje = "Esta cuenta no tiene contraseña local."
                });

            bool passwordCorrecta =
                await _usuarios.CheckPasswordAsync(
                    usuario, datos.PasswordActual);

            if (!passwordCorrecta)
                return Unauthorized(new
                {
                    mensaje = "Credenciales locales incorrectas."
                });

            string? clientId = _config["Google:ClientId"];

            if (string.IsNullOrWhiteSpace(clientId))
                return StatusCode(503, new
                {
                    mensaje = "Google no configurado."
                });

            GoogleJsonWebSignature.Payload google;

            try
            {
                google = await GoogleJsonWebSignature.ValidateAsync(
                    datos.Credential,
                    new GoogleJsonWebSignature.ValidationSettings
                    {
                        Audience = new[] { clientId }
                    });
            }
            catch (InvalidJwtException)
            {
                return Unauthorized(new
                {
                    mensaje = "Token de Google invalido."
                });
            }
            catch (HttpRequestException)
            {
                return StatusCode(503, new
                {
                    mensaje = "No se pudo verificar Google."
                });
            }


            if (!google.EmailVerified ||
                string.IsNullOrWhiteSpace(google.Subject))
                return Unauthorized(new
                {
                    mensaje = "Identidad de Google no verificada."
                });

            var propietario = await _usuarios.FindByLoginAsync(
                "Google", google.Subject);



            if (propietario != null)
            {
                if (propietario.Id == usuario.Id)
                    return Ok(new
                    {
                        mensaje = "Google ya esta vinculado a tu cuenta."
                    });

                return Conflict(new
                {
                    mensaje = "Esta cuenta Google ya pertenece a otro usuario."
                });
            }



            var accesos = await _usuarios.GetLoginsAsync(
                usuario);

            if (accesos.Any(
                x => x.LoginProvider == "Google"))
                return Conflict(new
                {
                    mensaje = "Ya tienes otra cuenta Google vinculada."
                });

            var resultado = await _usuarios.AddLoginAsync(
                usuario,
                new UserLoginInfo(
                    "Google",
                    google.Subject,
                    "Google"));


            if (!resultado.Succeeded)
                return Conflict(new
                {
                    mensaje = "No se pudo completar la vinculacion."
                });

            return Ok(new
            {
                mensaje = "Cuenta Google vinculada correctamente.",
                usuarioId = usuario.Id
            });
        }
    }
}
