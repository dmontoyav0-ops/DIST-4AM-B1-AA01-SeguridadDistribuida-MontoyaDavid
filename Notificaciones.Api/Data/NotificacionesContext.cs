using Microsoft.EntityFrameworkCore;
using Notificaciones.Api.Models;

namespace Notificaciones.Api.Data
{
    public class NotificacionesContext : DbContext
    {
        public NotificacionesContext(
            DbContextOptions<NotificacionesContext> options)
            : base(options)
        {
        }

        public DbSet<EnvioCorreo> EnviosCorreo { get; set; }
    }
}
