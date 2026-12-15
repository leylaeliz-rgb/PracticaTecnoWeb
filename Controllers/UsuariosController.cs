using BackofficeApi.Dtos;
using BackofficeApi.Services;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;

namespace BackofficeApi.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class UsuariosController : ControllerBase
{
    private readonly IUsuarioService _service;

    public UsuariosController(IUsuarioService service)
    {
        _service = service;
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
}