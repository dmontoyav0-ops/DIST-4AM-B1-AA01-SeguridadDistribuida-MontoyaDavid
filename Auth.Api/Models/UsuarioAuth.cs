using Microsoft.AspNetCore.Identity;

namespace Auth.Api.Models
{
    public class UsuarioAuth : IdentityUser
    {
        public bool Activo { get; set; } = false;
    }
}
