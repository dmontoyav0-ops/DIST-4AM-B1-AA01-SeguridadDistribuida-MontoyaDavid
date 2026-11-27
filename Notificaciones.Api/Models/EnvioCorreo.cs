using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Notificaciones.Api.Models
{
    [Table("EnviosCorreo")]
    public class EnvioCorreo
    {
        [Key]
        public int IdEnvio { get; set; }

        [StringLength(450)]
        public string? UsuarioId { get; set; }

        [Required]
        [StringLength(150)]
        public string Destinatario { get; set; } = string.Empty;

        [Required]
        [StringLength(200)]
        public string Asunto { get; set; } = string.Empty;

        [Required]
        [StringLength(30)]
        public string Estado { get; set; } = "Pendiente";

        public DateTime FechaUtc { get; set; } = DateTime.UtcNow;
    }
}
