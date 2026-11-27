using System.ComponentModel.DataAnnotations;

namespace Auth.Api.DTOs
{
    public class RestablecerPasswordDto
    {
        [Required]
        [EmailAddress]
        public string Correo { get; set; } = string.Empty;

        [Required]
        public string Token { get; set; } = string.Empty;

        [Required]
        public string NuevaPassword { get; set; } = string.Empty;

        [Required]
        [Compare(nameof(NuevaPassword))]
        public string ConfirmarPassword { get; set; } = string.Empty;
    }
}
