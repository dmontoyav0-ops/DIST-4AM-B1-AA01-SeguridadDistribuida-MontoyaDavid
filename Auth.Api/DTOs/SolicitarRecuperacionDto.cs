using System.ComponentModel.DataAnnotations;

namespace Auth.Api.DTOs
{
    public class SolicitarRecuperacionDto
    {
        [Required]
        [EmailAddress]
        public string Correo { get; set; } = string.Empty;
    }
}
