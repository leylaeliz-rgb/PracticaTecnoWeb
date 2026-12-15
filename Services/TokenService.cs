using System.Security.Claims;
using BackofficeApi.Configuracion;
using BackofficeApi.Models;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BackofficeApi.Services;

public interface ITokenService
{
    (string Token, DateTime Expira) Generar(Usuario usuario);
}

public class TokenService : ITokenService
{
    private readonly JwtOpciones _opciones;
    private readonly SigningCredentials _credenciales;
    private readonly JsonWebTokenHandler _manejador = new();

    public TokenService(IOptions<JwtOpciones> opciones)
    {
        // Se lee y valida la configuración una sola vez, no en cada login
        _opciones = opciones.Value;
        _credenciales = new SigningCredentials(
            new SymmetricSecurityKey(_opciones.ObtenerBytesClave()),
            SecurityAlgorithms.HmacSha256);
    }

    public (string Token, DateTime Expira) Generar(Usuario usuario)
    {
        var expira = DateTime.UtcNow.AddMinutes(_opciones.MinutosExpiracion);

        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub, usuario.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.Email, usuario.Email),
                new Claim("name", usuario.Nombre),
                new Claim("role", usuario.Rol)
            }),
            Expires = expira,
            Issuer = _opciones.Emisor,
            Audience = _opciones.Audiencia,
            SigningCredentials = _credenciales
        };

        return (_manejador.CreateToken(descriptor), expira);
    }
}
