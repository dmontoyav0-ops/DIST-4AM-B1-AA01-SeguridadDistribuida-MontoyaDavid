using Auth.Api.Data;
using Auth.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Security.Cryptography;
using System.Text;
using Auth.Api.Services;


var builder = WebApplication.CreateBuilder(args);


builder.Services.AddDbContext<AuthDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("ConexionSQL")));



builder.Services.AddIdentityCore<UsuarioAuth>(options =>
{
    options.User.RequireUniqueEmail = true;

    options.Password.RequiredLength = 10;
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireNonAlphanumeric = true;

    options.Lockout.DefaultLockoutTimeSpan =
        TimeSpan.FromMinutes(15);

    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.AllowedForNewUsers = true;
})
.AddRoles<IdentityRole>()
.AddEntityFrameworkStores<AuthDbContext>()
.AddSignInManager()
.AddDefaultTokenProviders();



var direccionUsuarios =
    builder.Configuration["Servicios:UsuariosApi"]
    ?? throw new InvalidOperationException(
        "Falta Servicios:UsuariosApi");

builder.Services.AddHttpClient("UsuariosApi", cliente =>
{
    cliente.BaseAddress = new Uri(direccionUsuarios);
    cliente.Timeout = TimeSpan.FromSeconds(25);
});



var claveJwt = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException(
        "Falta Jwt:Key en User Secrets");

var bytesClave = Convert.FromBase64String(claveJwt);

if (bytesClave.Length < 32)
    throw new InvalidOperationException(
        "La clave JWT debe tener al menos 32 bytes.");

var issuer = builder.Configuration["Jwt:Issuer"]
    ?? throw new InvalidOperationException("Falta Jwt:Issuer");

var audience = builder.Configuration["Jwt:Audience"]
    ?? throw new InvalidOperationException("Falta Jwt:Audience");

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;

        options.TokenValidationParameters =
            new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = issuer,

                ValidateAudience = true,
                ValidAudience = audience,

                ValidateLifetime = true,

                ValidateIssuerSigningKey = true,
                IssuerSigningKey =
                    new SymmetricSecurityKey(bytesClave),

                NameClaimType = "sub",
                RoleClaimType = "role",

                ClockSkew = TimeSpan.FromSeconds(30)
            };

        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
   
                string? id = context.Principal?
                    .FindFirst("sub")?.Value;

                string? version = context.Principal?
                    .FindFirst("sv")?.Value;

                if (string.IsNullOrWhiteSpace(id) ||
                    string.IsNullOrWhiteSpace(version))
                {
                    context.Fail("Sesion no valida.");
                    return;
                }

               
                var userManager = context.HttpContext
                    .RequestServices
                    .GetRequiredService<UserManager<UsuarioAuth>>();

                var usuario = await userManager.FindByIdAsync(id);

                if (usuario == null || !usuario.Activo)
                {
                    context.Fail("Cuenta no disponible.");
                    return;
                }

                var versionActual = Base64UrlEncoder.Encode(
                    HMACSHA256.HashData(
                        bytesClave,
                        Encoding.UTF8.GetBytes(
                            usuario.SecurityStamp ?? "")
                    )
                );

                var rolesActuales =
                    (await userManager.GetRolesAsync(usuario))
                    .OrderBy(r => r, StringComparer.Ordinal)
                    .ToArray();

                var rolesToken = context.Principal!
                    .FindAll("role")
                    .Select(c => c.Value)
                    .OrderBy(r => r, StringComparer.Ordinal)
                    .ToArray();

                if (version != versionActual ||
                    !rolesToken.SequenceEqual(rolesActuales))
                {
                    context.Fail("Sesion desactualizada.");
                }
            }
        };

    });

builder.Services.AddAuthorization();
builder.Services.AddControllers();

builder.Services.AddHttpClient("NotificacionesApi", cliente =>
{
    var direccion = builder.Configuration[
        "Servicios:NotificacionesApi"];

    if (string.IsNullOrWhiteSpace(direccion))
        throw new InvalidOperationException(
            "Falta la direccion de Notificaciones.Api.");

    cliente.BaseAddress = new Uri(direccion);
    cliente.Timeout = TimeSpan.FromSeconds(25);
});

builder.Services.AddScoped<NotificacionesService>();


builder.Services.Configure<DataProtectionTokenProviderOptions>(
    opciones =>
    {
        opciones.TokenLifespan = TimeSpan.FromHours(1);
    });

var app = builder.Build();


using (var scope = app.Services.CreateScope())
{
    var roleManager = scope.ServiceProvider
        .GetRequiredService<RoleManager<IdentityRole>>();

    string[] roles = { "Cliente", "Administrador" };

    foreach (var rol in roles)
    {
        if (!await roleManager.RoleExistsAsync(rol))
        {
            var resultado = await roleManager.CreateAsync(
                new IdentityRole(rol));

            if (!resultado.Succeeded)
                throw new InvalidOperationException(
                    $"No se pudo crear el rol {rol}");
        }
    }
}


var correoAdmin =
    builder.Configuration["AdministradorInicial:Correo"];

if (!string.IsNullOrWhiteSpace(correoAdmin))
{
    using var scope = app.Services.CreateScope();

    var userManager = scope.ServiceProvider
        .GetRequiredService<UserManager<UsuarioAuth>>();

    var usuario = await userManager.FindByEmailAsync(
        correoAdmin.Trim());

    if (usuario == null || !usuario.Activo)
    {
        throw new InvalidOperationException(
            "La cuenta inicial debe existir y estar activa.");
    }

    if (!await userManager.IsInRoleAsync(
        usuario, "Administrador"))
    {
        var resultado = await userManager.AddToRoleAsync(
            usuario, "Administrador");

        if (!resultado.Succeeded)
        {
            throw new InvalidOperationException(
                "No se pudo asignar el rol Administrador.");
        }

        if (await userManager.IsInRoleAsync(usuario, "Cliente"))
        {
            var quitarCliente =
                await userManager.RemoveFromRoleAsync(
                    usuario, "Cliente");

            if (!quitarCliente.Succeeded)
            {
                throw new InvalidOperationException(
                    "No se pudo completar el cambio de rol.");
            }
        }

        await userManager.UpdateSecurityStampAsync(usuario);
    }
}



app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
