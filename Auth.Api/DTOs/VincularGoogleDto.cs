using System.ComponentModel.DataAnnotations;

namespace Auth.Api.DTOs
{
    public class VincularGoogleDto
    {
        [Required]
        public string Credential { get; set; } = string.Empty;

        [Required]
        public string PasswordActual { get; set; } = string.Empty;
    }
}
