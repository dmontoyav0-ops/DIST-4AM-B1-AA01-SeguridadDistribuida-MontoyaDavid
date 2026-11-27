using System.ComponentModel.DataAnnotations;

namespace Usuarios.Api.DTOs
{
    public class EditarPerfilDto
    {
        [Required]
        [StringLength(150)]
        public string NombreCompleto { get; set; } = string.Empty;

        [StringLength(20)]
        public string? Telefono { get; set; }

        [StringLength(100)]
        public string? Ciudad { get; set; }
    }
}
