using System.ComponentModel.DataAnnotations;

namespace Auth.Api.DTOs
{
    public class CambiarEstadoDto
    {
        [Required]
        public bool? Activo { get; set; }
    }
}
