using Auth.Api.DTOs;
using Auth.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace Auth.Api.Controllers
{
    [Route("api/auth")]
    [ApiController]
    public class LoginController : ControllerBase
    {
        private readonly UserManager<UsuarioAuth> _userManager;
        private readonly SignInManager<UsuarioAuth> _signInManager;
        private readonly IConfiguration _config;

        public LoginController(
            UserManager<UsuarioAuth> userManager,
            SignInManager<UsuarioAuth> signInManager,
            IConfiguration config)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _config = config;
        }

        [AllowAnonymous]
        [HttpPost("login")]
        public async Task<IActionResult> Login(
            [FromBody] LoginDto datos)
        {
          
            var usuario = await _userManager.FindByEmailAsync(
                datos.Correo.Trim());

            if (usuario == null || !usuario.Activo)
                return Unauthorized(new
                {
                    mensaje = "Credenciales invalidas o cuenta no disponible."
                });

            var resultado = await _signInManager
                .CheckPasswordSignInAsync(
                    usuario,
                    datos.Password,
                    lockoutOnFailure: true);

            if (!resultado.Succeeded)
                return Unauthorized(new
                {
                    mensaje = "Credenciales invalidas o cuenta no disponible."
                });

            var roles = await _userManager.GetRolesAsync(usuario);


            var claims = new List<Claim>
            {
                new Claim("sub", usuario.Id),
                new Claim("email", usuario.Email ?? ""),
                new Claim("jti", Guid.NewGuid().ToString())
            };

            foreach (var rol in roles)
            {
                claims.Add(new Claim("role", rol));
            }


            var clave = Convert.FromBase64String(
                _config["Jwt:Key"]!);

            var versionSesion = Base64UrlEncoder.Encode(
                HMACSHA256.HashData(
                    clave,
                    Encoding.UTF8.GetBytes(
                        usuario.SecurityStamp ?? "")
                )
            );

 
            claims.Add(new Claim("sv", versionSesion));


            var llave = new SymmetricSecurityKey(clave);

            var firma = new SigningCredentials(
                llave,
                SecurityAlgorithms.HmacSha256);

            var vencimiento =
                DateTime.UtcNow.AddMinutes(30);

            var jwt = new JwtSecurityToken(
                issuer: _config["Jwt:Issuer"],
                audience: _config["Jwt:Audience"],
                claims: claims,
                expires: vencimiento,
                signingCredentials: firma
            );

            var token = new JwtSecurityTokenHandler()
                .WriteToken(jwt);

            return Ok(new
            {
                mensaje = "Inicio de sesion correcto.",
                token = token,
                tipo = "Bearer",
                expiraUtc = vencimiento
            });
        }
    }
}
