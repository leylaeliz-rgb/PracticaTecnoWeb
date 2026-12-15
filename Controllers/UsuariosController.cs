using BackofficeApi.Dtos;
using BackofficeApi.Services;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;

namespace BackofficeApi.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class UsuariosController : ControllerBase
{
    private readonly IUsuarioService _service;
    private readonly ILogger<UsuariosController> _logger;

    public UsuariosController(IUsuarioService service, ILogger<UsuariosController> logger)
    {
        _service = service;
        _logger = logger;
    }

    [HttpGet]
    [Authorize(Roles = "Administrador")]
    public async Task<ActionResult<IEnumerable<UsuarioDto>>> Listar()
    {
        return Ok(await _service.ListarAsync());
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<UsuarioDto>> ObtenerPorId(int id)
    {
        // Un usuario solo puede verse a sí mismo, salvo que sea Administrador
        var esElMismo = User.FindFirstValue("sub") == id.ToString();
        if (!esElMismo && !User.IsInRole("Administrador"))
        {
            return Forbid();
        }

        var usuario = await _service.ObtenerPorIdAsync(id);
        return usuario is null ? NotFound() : Ok(usuario);
    }

    [HttpPost]
    [Authorize(Roles = "Administrador")]
    public async Task<ActionResult<UsuarioDto>> Crear(UsuarioCrearDto dto)
    {
        var creado = await _service.CrearAsync(dto);
        if (creado is null)
        {
            return Conflict(new { mensaje = "Ya existe un usuario con ese correo" });
        }

        return CreatedAtAction(nameof(ObtenerPorId), new { id = creado.Id }, creado);
    }

    [HttpPut("{id:int}/telefono")]
    [EnableRateLimiting("Escritura")]
    public async Task<ActionResult<UsuarioDto>> ActualizarNumero(string telefono, int id)
    {
        var idToken = User.FindFirstValue("sub");
        var esElMismo = idToken == id.ToString();
        if (!esElMismo && !User.IsInRole("Administrador")) // permiso ANTES de buscar el usuario
        {
            _logger.LogWarning("Acceso denegado: el usuario {UsuarioId} intentó cambiar el teléfono del usuario {IdSolicitado}",
            idToken, id);
            return Forbid(); // 403
        }
        if (!await _service.ActualizarNumeroAsync(telefono, id))
        {
            return NotFound(); // 404 (solo lo ve un admin o el mismo usuario)
        }
        _logger.LogInformation("Teléfono actualizado para el usuario {IdActualizado} por el usuario {UsuarioId}", id, idToken);
        return NoContent(); // 204 (sin loguear el valor del telefono)
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Administrador")]
    public async Task<IActionResult> Eliminar(int id)
    {
        if (!await _service.EliminarAsync(id))
        {
            return NotFound();
        }

        _logger.LogInformation("Usuario {IdEliminado} eliminado por el usuario {UsuarioId}", id, User.FindFirstValue("sub"));
        return NoContent();
    }
}
