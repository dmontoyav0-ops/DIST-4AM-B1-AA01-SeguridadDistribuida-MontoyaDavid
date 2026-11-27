using Microsoft.EntityFrameworkCore;
using Notificaciones.Api.Data;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<NotificacionesContext>(
    options => options.UseSqlServer(
        builder.Configuration.GetConnectionString(
            "ConexionSQL")));

builder.Services.AddControllers();

var app = builder.Build();

app.UseHttpsRedirection();
app.UseAuthorization();

app.MapControllers();

app.Run();
