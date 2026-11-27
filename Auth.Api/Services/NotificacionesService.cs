using System.Net.Http.Json;

namespace Auth.Api.Services
{
    public class NotificacionesService
    {
        private readonly IHttpClientFactory _factory;
        private readonly IConfiguration _config;
        private readonly ILogger<NotificacionesService> _logger;

        public NotificacionesService(
            IHttpClientFactory factory,
            IConfiguration config,
            ILogger<NotificacionesService> logger)
        {
            _factory = factory;
            _config = config;
            _logger = logger;
        }

        public async Task<bool> EnviarBienvenidaAsync(
            string usuarioId,
            string correo)
        {
 


            string? clave =
                _config["SeguridadInterna:ApiKey"];

            if (string.IsNullOrWhiteSpace(clave))
            {
                _logger.LogWarning(
                    "Falta la clave interna para notificaciones.");
                return false;
            }

            using var peticion = new HttpRequestMessage(
                HttpMethod.Post,
                "api/notificaciones/interno/enviar");

            peticion.Headers.Add("X-Service-Key", clave);

            peticion.Content = JsonContent.Create(new
            {
                usuarioId = usuarioId,
                destinatario = correo,
                asunto = "Bienvenido a SeguridadDistribuida",
                mensaje =
                    "Tu cuenta fue registrada correctamente. " +
                    "Bienvenido a nuestro sistema."
            });

            try
            {

                var cliente =
                    _factory.CreateClient("NotificacionesApi");

                using var respuesta =
                    await cliente.SendAsync(peticion);

                if (!respuesta.IsSuccessStatusCode)
                {
                    _logger.LogWarning(
                        "Notificaciones.Api respondio HTTP {Codigo}",
                        (int)respuesta.StatusCode);
                }

                return respuesta.IsSuccessStatusCode;
            }
            catch (HttpRequestException)
            {
                _logger.LogWarning(
                    "No fue posible conectar con Notificaciones.Api.");
                return false;
            }
            catch (TaskCanceledException)
            {
                _logger.LogWarning(
                    "Tiempo de espera agotado en Notificaciones.Api.");
                return false;
            }
        }

        public async Task<bool> EnviarRecuperacionAsync(
            string usuarioId,
            string correo,
            string enlace)
        {
            string? clave = _config["SeguridadInterna:ApiKey"];

            if (string.IsNullOrWhiteSpace(clave))
                return false;

            using var peticion = new HttpRequestMessage(
                HttpMethod.Post,
                "api/notificaciones/interno/enviar");

            peticion.Headers.Add("X-Service-Key", clave);

            peticion.Content = JsonContent.Create(new
            {
                usuarioId,
                destinatario = correo,
                asunto = "Recuperacion de contraseña - AA01",
                mensaje =
                    "Se solicito restablecer tu contraseña.\n\n" +
                    "Abre este enlace en la computadora " +
                    "donde se ejecuta Auth.Api:\n\n" +
                    enlace + "\n\n" +
                    "El enlace caduca en una hora.\n" +
                    "Si no solicitaste el cambio, ignora este mensaje."
            });

            try
            {
                var cliente = _factory.CreateClient(
                    "NotificacionesApi");

                using var respuesta =
                    await cliente.SendAsync(peticion);

                return respuesta.IsSuccessStatusCode;
            }
            catch (HttpRequestException)
            {
                _logger.LogWarning(
                    "No se pudo conectar con Notificaciones.Api.");
                return false;
            }
            catch (TaskCanceledException)
            {
                _logger.LogWarning(
                    "Tiempo de espera agotado en Notificaciones.Api.");
                return false;
            }
        }

    }
}
