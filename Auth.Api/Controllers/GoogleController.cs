using Auth.Api.Models;
using Auth.Api.Services;
using Google.Apis.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace Auth.Api.Controllers
{
    [ApiController]
    [Route("api/auth/google")]
    public class GoogleController : ControllerBase
    {
        private readonly UserManager<UsuarioAuth> _usuarios;
        private readonly IConfiguration _config;
        private readonly IHttpClientFactory _factory;
        private readonly NotificacionesService _notificaciones;

        public GoogleController(
            UserManager<UsuarioAuth> usuarios,
            IConfiguration config,
            IHttpClientFactory factory,
            NotificacionesService notificaciones)
        {
            _usuarios = usuarios;
            _config = config;
            _factory = factory;
            _notificaciones = notificaciones;
        }

        [AllowAnonymous]
        [HttpGet]
        public IActionResult PaginaGoogle()
        {
            string? clientId = _config["Google:ClientId"];

            if (string.IsNullOrWhiteSpace(clientId))
            {
                return StatusCode(503, new
                {
                    mensaje = "Falta Google:ClientId."
                });
            }

            string clientIdSeguro = WebUtility.HtmlEncode(clientId);

            Response.Headers["Cache-Control"] = "no-store";
            Response.Headers["X-Content-Type-Options"] = "nosniff";

            string html = $$"""
            <!DOCTYPE html>
            <html lang="es">
            <head>
                <meta charset="UTF-8">
                <meta name="viewport"
                      content="width=device-width, initial-scale=1">
                <title>SeguridadDistribuida - Google</title>
                <script src="https://accounts.google.com/gsi/client"
                        async defer></script>
            </head>
            <body style="font-family:Arial;
                         max-width:480px;
                         margin:80px auto;
                         padding:20px">

                <h2>SeguridadDistribuida AA01</h2>
                <p>Inicio de sesión con Google</p>

                <div id="g_id_onload"
                     data-client_id="{{clientIdSeguro}}"
                     data-login_uri="https://localhost:7101/api/auth/google/callback"
                     data-ux_mode="redirect"
                     data-auto_prompt="false">
                </div>

                <div class="g_id_signin"
                     data-type="standard"
                     data-size="large"
                     data-theme="outline">
                </div>

            </body>
            </html>
            """;

            return Content(html, "text/html; charset=utf-8");
        }

        [AllowAnonymous]
        [HttpPost("callback")]
        public async Task<IActionResult> Callback(
            [FromForm] string credential,
            [FromForm(Name = "g_csrf_token")] string csrfToken)
        {
            Response.Headers["Cache-Control"] = "no-store";

            string? cookie = Request.Cookies["g_csrf_token"];

            if (string.IsNullOrWhiteSpace(cookie) ||
                string.IsNullOrWhiteSpace(csrfToken) ||
                string.IsNullOrWhiteSpace(credential))
            {
                return BadRequest(new
                {
                    mensaje = "Solicitud de Google no valida."
                });
            }

            byte[] recibida = Encoding.UTF8.GetBytes(csrfToken);
            byte[] esperada = Encoding.UTF8.GetBytes(cookie);

            if (recibida.Length != esperada.Length ||
                !CryptographicOperations.FixedTimeEquals(
                    recibida, esperada))
            {
                return BadRequest(new
                {
                    mensaje = "Validacion CSRF fallida."
                });
            }

            string? clientId = _config["Google:ClientId"];

            if (string.IsNullOrWhiteSpace(clientId))
            {
                return StatusCode(503, new
                {
                    mensaje = "Google no esta configurado."
                });
            }

            GoogleJsonWebSignature.Payload datos;

            try
            {
                datos = await GoogleJsonWebSignature.ValidateAsync(
                    credential,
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

            if (!datos.EmailVerified ||
                string.IsNullOrWhiteSpace(datos.Subject) ||
                string.IsNullOrWhiteSpace(datos.Email))
            {
                return Unauthorized(new
                {
                    mensaje = "Google no verifico la identidad."
                });
            }

            var usuario = await _usuarios.FindByLoginAsync(
                "Google",
                datos.Subject);

            bool cuentaNueva = false;

            if (usuario == null)
            {
                usuario = await _usuarios.FindByEmailAsync(
                    datos.Email);

                if (usuario != null)
                {
                    return Conflict(new
                    {
                        mensaje = "Esta cuenta ya existe. Inicia sesion local y vincula Google desde tu cuenta."
                    });
                }
                else
                {
                    usuario = new UsuarioAuth
                    {
                        UserName = datos.Email,
                        Email = datos.Email,
                        EmailConfirmed = true,
                        Activo = false
                    };

                    var creacion = await _usuarios.CreateAsync(
                        usuario);

                    if (!creacion.Succeeded)
                    {
                        return BadRequest(new
                        {
                            mensaje = "No se pudo crear el usuario.",
                            errores = creacion.Errors
                                .Select(e => e.Description)
                        });
                    }

                    var asignacion = await _usuarios
                        .AddToRoleAsync(usuario, "Cliente");

                    if (!asignacion.Succeeded)
                    {
                        return StatusCode(503, new
                        {
                            mensaje = "No se pudo asignar el rol."
                        });
                    }

                    var vinculacion = await _usuarios
                        .AddLoginAsync(
                            usuario,
                            new UserLoginInfo(
                                "Google",
                                datos.Subject,
                                "Google"));

                    if (!vinculacion.Succeeded)
                    {
                        return StatusCode(503, new
                        {
                            mensaje = "No se pudo vincular Google."
                        });
                    }

                    string? claveInterna =
                        _config["SeguridadInterna:ApiKey"];

                    if (string.IsNullOrWhiteSpace(claveInterna))
                    {
                        return StatusCode(503, new
                        {
                            mensaje = "Falta la clave interna."
                        });
                    }

                    using var peticion = new HttpRequestMessage(
                        HttpMethod.Post,
                        "api/usuarios/interno/perfiles");

                    peticion.Headers.Add(
                        "X-Service-Key",
                        claveInterna);

                    peticion.Content = JsonContent.Create(new
                    {
                        usuarioId = usuario.Id,
                        nombreCompleto =
                            string.IsNullOrWhiteSpace(datos.Name)
                                ? "Usuario Google"
                                : datos.Name,
                        telefono = "Pendiente",
                        ciudad = "Pendiente"
                    });

                    try
                    {
                        var cliente = _factory
                            .CreateClient("UsuariosApi");

                        using var respuesta = await cliente
                            .SendAsync(peticion);

                        if (!respuesta.IsSuccessStatusCode)
                        {
                            return StatusCode(503, new
                            {
                                mensaje = "No se pudo crear el perfil."
                            });
                        }
                    }
                    catch (HttpRequestException)
                    {
                        return StatusCode(503, new
                        {
                            mensaje = "Usuarios.Api no disponible."
                        });
                    }
                    catch (TaskCanceledException)
                    {
                        return StatusCode(503, new
                        {
                            mensaje = "Usuarios.Api no respondio a tiempo."
                        });
                    }


                    usuario.Activo = true;

                    var activacion = await _usuarios
                        .UpdateAsync(usuario);

                    if (!activacion.Succeeded)
                    {
                        return StatusCode(503, new
                        {
                            mensaje = "No se pudo activar la cuenta."
                        });
                    }

                    cuentaNueva = true;
                }
            }


            if (!usuario.Activo)
            {
                return Forbid();
            }

            var roles = await _usuarios.GetRolesAsync(usuario);

            string? configuracionClave = _config["Jwt:Key"];

            if (string.IsNullOrWhiteSpace(configuracionClave))
            {
                return StatusCode(503, new
                {
                    mensaje = "JWT no configurado."
                });
            }



            byte[] claveJwt = Convert.FromBase64String(
                configuracionClave);

            string versionSesion = Base64UrlEncoder.Encode(
                HMACSHA256.HashData(
                    claveJwt,
                    Encoding.UTF8.GetBytes(
                        usuario.SecurityStamp ?? "")
                )
            );

            var claims = new List<Claim>
            {
                new Claim("sub", usuario.Id),
                new Claim("email", usuario.Email!),
                new Claim("jti", Guid.NewGuid().ToString()),
                new Claim("sv", versionSesion)
            };

            foreach (var rol in roles)
            {
                claims.Add(new Claim("role", rol));
            }



            DateTime vencimiento =
                DateTime.UtcNow.AddMinutes(30);

            var jwt = new JwtSecurityToken(
                issuer: _config["Jwt:Issuer"],
                audience: _config["Jwt:Audience"],
                claims: claims,
                expires: vencimiento,
                signingCredentials: new SigningCredentials(
                    new SymmetricSecurityKey(claveJwt),
                    SecurityAlgorithms.HmacSha256)
            );

            string token = new JwtSecurityTokenHandler()
                .WriteToken(jwt);

            bool? correoEnviado = null;

            if (cuentaNueva)
            {
                correoEnviado = await _notificaciones
                    .EnviarBienvenidaAsync(
                        usuario.Id,
                        usuario.Email!);
            }

            return Ok(new
            {
                mensaje = "Inicio de sesion con Google correcto.",
                proveedor = "Google",
                usuarioId = usuario.Id,
                roles,
                token,
                tipo = "Bearer",
                expiraUtc = vencimiento,
                correoEnviado
            });
        }
    }
}
