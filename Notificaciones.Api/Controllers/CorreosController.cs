using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.AspNetCore.Mvc;
using MimeKit;
using Notificaciones.Api.Data;
using Notificaciones.Api.DTOs;
using Notificaciones.Api.Models;
using System.Security.Cryptography;
using System.Text;

namespace Notificaciones.Api.Controllers
{
    [ApiController]
    [Route("api/notificaciones")]
    public class CorreosController : ControllerBase
    {
        private readonly NotificacionesContext _context;
        private readonly IConfiguration _config;
        private readonly ILogger<CorreosController> _logger;

        public CorreosController(
            NotificacionesContext context,
            IConfiguration config,
            ILogger<CorreosController> logger)
        {
            _context = context;
            _config = config;
            _logger = logger;
        }

        [HttpPost("interno/enviar")]
        public async Task<IActionResult> EnviarCorreo(
            [FromBody] EnviarCorreoDto datos,
            [FromHeader(Name = "X-Service-Key")] string? clave)
        {
            string? esperada =
                _config["SeguridadInterna:ApiKey"];

            if (string.IsNullOrWhiteSpace(esperada))
                return StatusCode(503, new
                {
                    mensaje = "Servicio interno sin configurar."
                });

            if (!ClaveValida(clave, esperada))
                return Unauthorized();


            if (_config.GetValue<bool>("Pruebas:SimularTimeout"))
            {
                return StatusCode(503, new
                {
                    mensaje = "SIMULACION DE TIMEOUT ACTIVADA"
                });
            }

            if (datos.Asunto.Contains('\r') ||
                datos.Asunto.Contains('\n'))
                return BadRequest(new
                {
                    mensaje = "Asunto no valido."
                });

            string? host = _config["Smtp:Host"];
            string? usuario = _config["Smtp:Usuario"];
            string? password = _config["Smtp:Password"];

            if (!int.TryParse(
                    _config["Smtp:Puerto"], out int puerto) ||
                string.IsNullOrWhiteSpace(host) ||
                string.IsNullOrWhiteSpace(usuario) ||
                string.IsNullOrWhiteSpace(password))
            {
                return StatusCode(503, new
                {
                    mensaje = "SMTP no configurado."
                });
            }



            var envio = new EnvioCorreo
            {
                UsuarioId = datos.UsuarioId,
                Destinatario = datos.Destinatario,
                Asunto = datos.Asunto,
                Estado = "Pendiente",
                FechaUtc = DateTime.UtcNow
            };

            _context.EnviosCorreo.Add(envio);
            await _context.SaveChangesAsync();

            try
            {
                var mensaje = new MimeMessage();

                mensaje.From.Add(
                    MailboxAddress.Parse(usuario));

                mensaje.To.Add(
                    MailboxAddress.Parse(datos.Destinatario));

                mensaje.Subject = datos.Asunto;

                mensaje.Body = new TextPart("plain")
                {
                    Text = datos.Mensaje
                };

                using var smtp = new SmtpClient();

                smtp.Timeout = 15000;

                await smtp.ConnectAsync(
                    host,
                    puerto,
                    SecureSocketOptions.StartTls);
                await smtp.AuthenticateAsync(
                    usuario, password);

                var resultado = await smtp.SendAsync(mensaje);

                if (!resultado.AcceptedRecipients.Any() ||
                    resultado.RejectedRecipients.Any())
                {
                    throw new InvalidOperationException(
                        "El servidor no acepto el destinatario.");
                }

                await smtp.DisconnectAsync(true);
                envio.Estado = "Enviado";
                await _context.SaveChangesAsync();
                return Ok(new
                {
                    mensaje = "Correo aceptado por el servidor SMTP.",
                    envio.IdEnvio,
                    envio.Estado
                });
            }
            catch (Exception ex)
            {



                _logger.LogWarning(
                    "Fallo el envio {IdEnvio}. Tipo: {Tipo}",
                    envio.IdEnvio,
                    ex.GetType().Name);

                envio.Estado = "Error";
                await _context.SaveChangesAsync();

                return StatusCode(503, new
                {
                    mensaje = "No se pudo enviar el correo.",
                    envio.IdEnvio
                });
            }
        }

        private static bool ClaveValida(
            string? recibida,
            string esperada)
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
