using BackofficeApi.Dtos;
using BackofficeApi.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;

namespace BackofficeApi.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ProductosController : ControllerBase
{
    private readonly IProductoService _service;

    public ProductosController(IProductoService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<PaginaDto<ProductoDto>>> Listar(
        [FromQuery] int? categoriaId,
        [FromQuery] PaginacionQuery paginacion)
    {
        return Ok(await _service.ListarAsync(categoriaId, paginacion));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ProductoDto>> ObtenerPorId(int id)
    {
        var producto = await _service.ObtenerPorIdAsync(id);
        return producto is null ? NotFound() : Ok(producto);
    }

    [HttpPost]
    [Authorize(Roles = "Administrador")]
    [EnableRateLimiting("Escritura")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ProductoDto>> Crear(ProductoCrearDto dto)
    {
        var creado = await _service.CrearAsync(dto);
        if (creado is null)
        {
            return BadRequest(new { mensaje = "La categoría indicada no existe" });
        }

        return CreatedAtAction(nameof(ObtenerPorId), new { id = creado.Id }, creado);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Administrador, Supervisor")]
    public async Task<IActionResult> Actualizar(int id, ProductoCrearDto dto)
    {
        var resultado = await _service.ActualizarAsync(id, dto);
        return resultado switch
        {
            ResultadoActualizacionProducto.Actualizado => NoContent(),
            ResultadoActualizacionProducto.CategoriaInvalida => BadRequest(new { mensaje = "La categoría indicada no existe" }),
            _ => NotFound()
        };
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Administrador")]
    public async Task<IActionResult> Eliminar(int id)
    {
        return await _service.EliminarAsync(id) ? NoContent() : NotFound();
    }
}
