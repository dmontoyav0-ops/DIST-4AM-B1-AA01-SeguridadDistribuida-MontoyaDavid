using System.ComponentModel.DataAnnotations;

namespace Auth.Api.DTOs
{
    public class CambiarRolDto
    {
        [Required]
        [RegularExpression("^(Cliente|Administrador)$",
            ErrorMessage = "Rol no permitido.")]
        public string Rol { get; set; } = string.Empty;
    }
}
