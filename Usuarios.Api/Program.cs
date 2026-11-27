using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Net;
using System.Net.Http.Headers;
using Usuarios.Api.Data;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDbContext<UsuariosContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("ConexionSQL")));

var direccionAuth = builder.Configuration["Servicios:AuthApi"]
    ?? throw new InvalidOperationException(
        "Falta Servicios:AuthApi en appsettings.json");

var uriAuth = new Uri(direccionAuth);

if (uriAuth.Scheme != Uri.UriSchemeHttps)
    throw new InvalidOperationException(
        "La comunicacion con Auth.Api debe usar HTTPS.");

builder.Services.AddHttpClient("AuthApi", cliente =>
{
    cliente.BaseAddress = uriAuth;
    cliente.Timeout = TimeSpan.FromSeconds(5);
});

var claveServicio =
    builder.Configuration["SeguridadInterna:ApiKey"]
    ?? throw new InvalidOperationException(
        "Falta SeguridadInterna:ApiKey");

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
                var autorizacion = context.HttpContext
                    .Request.Headers.Authorization.ToString();

                if (!autorizacion.StartsWith(
                    "Bearer ", StringComparison.OrdinalIgnoreCase))
                {
                    context.Fail("Falta el token.");
                    return;
                }

                var token = autorizacion.Substring(7).Trim();

                if (string.IsNullOrWhiteSpace(token))
                {
                    context.Fail("Token vacio.");
                    return;
                }
                var fabrica = context.HttpContext.RequestServices
                    .GetRequiredService<IHttpClientFactory>();

                var cliente = fabrica.CreateClient("AuthApi");

                using var peticion = new HttpRequestMessage(
                    HttpMethod.Get,
                    "api/auth/interno/validar-sesion");

                peticion.Headers.Authorization =
                    new AuthenticationHeaderValue(
                        "Bearer", token);

                peticion.Headers.Add(
                    "X-Service-Key", claveServicio);

                try
                {
                    using var respuesta =
                        await cliente.SendAsync(peticion);

                    if (respuesta.StatusCode !=
                        HttpStatusCode.NoContent)
                    {
                        context.Fail(
                            "Sesion no autorizada o no vigente.");
                    }
                }
                catch (HttpRequestException)
                {
                    context.Fail(
                        "No se pudo contactar con Auth.Api.");
                }
                catch (TaskCanceledException)
                {
                    context.Fail(
                        "Tiempo de espera agotado.");
                }
            }
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddControllers();

var app = builder.Build();


app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();


app.Run();
