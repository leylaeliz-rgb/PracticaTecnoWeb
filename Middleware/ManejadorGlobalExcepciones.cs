using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using System.Security.Cryptography;

namespace BackofficeApi.Middleware;

public class ManejadorGlobalExcepciones : IExceptionHandler
{
    // Código no estándar (lo usa Nginx) para "el cliente cerró la conexión"
    private const int ClienteCerroPeticion = 499;

    private readonly ILogger<ManejadorGlobalExcepciones> _logger;
    private readonly IProblemDetailsService _problemas;

    public ManejadorGlobalExcepciones(
        ILogger<ManejadorGlobalExcepciones> logger,
        IProblemDetailsService problemas)
    {
        _logger = logger;
        _problemas = problemas;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext contexto,
        Exception excepcion,
        CancellationToken cancelacion)
    {
        // El cliente canceló la petición: no es un error del servidor, no hay a quién responder
        if (excepcion is OperationCanceledException && contexto.RequestAborted.IsCancellationRequested)
        {
            _logger.LogInformation("Petición cancelada por el cliente en {Metodo} {Ruta}",
                contexto.Request.Method, contexto.Request.Path.Value);
            contexto.Response.StatusCode = ClienteCerroPeticion;
            return true;
        }

        var (estado, titulo) = Clasificar(excepcion);

        if (estado == StatusCodes.Status500InternalServerError)
        {
            _logger.LogError(excepcion, "Excepción no controlada en {Metodo} {Ruta}",
                contexto.Request.Method, contexto.Request.Path.Value);
        }
        else
        {
            _logger.LogWarning("Conflicto al guardar en {Metodo} {Ruta}: {Detalle}",
                contexto.Request.Method, contexto.Request.Path.Value, excepcion.InnerException?.Message ?? excepcion.Message);
        }

        contexto.Response.StatusCode = estado;

        return await _problemas.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = contexto,
            ProblemDetails = new ProblemDetails
            {
                Status = estado,
                Title = titulo,
                Extensions = { ["correlationId"] = contexto.Items["CorrelationId"]?.ToString() }
            }
        });
    }

    // Solo algunos errores de base de datos son realmente un conflicto (409); el resto es un 500
    private static (int Estado, string Titulo) Clasificar(Exception excepcion) => excepcion switch
    {
        DbUpdateConcurrencyException =>
            (StatusCodes.Status409Conflict, "El registro fue modificado por otra persona; vuelve a cargarlo"),

        DbUpdateException { InnerException: MySqlException { ErrorCode: MySqlErrorCode.DuplicateKeyEntry } } =>
            (StatusCodes.Status409Conflict, "Ya existe un registro con esos datos"),

        DbUpdateException { InnerException: MySqlException { ErrorCode: MySqlErrorCode.RowIsReferenced2 or MySqlErrorCode.NoReferencedRow2 } } =>
            (StatusCodes.Status409Conflict, "El registro está relacionado con otros datos"),

        CryptographicException => // incluye AuthenticationTagMismatchException
            (StatusCodes.Status500InternalServerError, "No se pudo procesar un dato protegido"),

        _ => (StatusCodes.Status500InternalServerError, "Ocurrió un error interno")
    };
}
