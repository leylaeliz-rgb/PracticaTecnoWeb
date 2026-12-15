namespace BackofficeApi.Configuracion;

/// <summary>
/// Valores de la sección "Jwt" de la configuración.
/// La clave se genera con `openssl rand -base64 32`, por eso se decodifica de Base64.
/// </summary>
public class JwtOpciones
{
    public const string Seccion = "Jwt";

    public string Clave { get; set; } = string.Empty;
    public string Emisor { get; set; } = string.Empty;
    public string Audiencia { get; set; } = string.Empty;
    public int MinutosExpiracion { get; set; } = 30;

    public byte[] ObtenerBytesClave()
    {
        if (string.IsNullOrWhiteSpace(Clave))
        {
            throw new InvalidOperationException("Falta el secreto Jwt:Clave");
        }

        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(Clave);
        }
        catch (FormatException)
        {
            throw new InvalidOperationException("Jwt:Clave debe estar en Base64 (genérala con: openssl rand -base64 32)");
        }

        // HMAC-SHA256 necesita al menos 256 bits de clave
        if (bytes.Length < 32)
        {
            throw new InvalidOperationException("Jwt:Clave debe tener al menos 32 bytes (256 bits)");
        }

        return bytes;
    }
}
