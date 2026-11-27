using System.ComponentModel.DataAnnotations;

namespace Notificaciones.Api.DTOs
{
    public class EnviarCorreoDto
    {
        public string? UsuarioId { get; set; }

        [Required]
        [EmailAddress]
        [MaxLength(254)]
        public string Destinatario { get; set; } = string.Empty;

        [Required]
        [StringLength(200)]
        public string Asunto { get; set; } = string.Empty;

        [Required]
        [StringLength(10000)]
        public string Mensaje { get; set; } = string.Empty;
    }
}
