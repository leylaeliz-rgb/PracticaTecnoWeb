using System.Linq.Expressions;
using BackofficeApi.Data;
using BackofficeApi.Dtos;
using BackofficeApi.Models;
using Microsoft.EntityFrameworkCore;

namespace BackofficeApi.Services;

public class ProductoService : IProductoService
{
    // Una sola proyección para todas las consultas: EF la traduce a SQL con el JOIN a Categorias
    private static readonly Expression<Func<Producto, ProductoDto>> ADto = p => new ProductoDto
    {
        Id = p.Id,
        Nombre = p.Nombre,
        Precio = p.Precio,
        Stock = p.Stock,
        CategoriaId = p.CategoriaId,
        CategoriaNombre = p.Categoria!.Nombre,
        Sku = p.Sku,
        NotaInterna = p.NotaInterna
    };

    private readonly AppDbContext _db;
    private readonly ICifradoService _cifrado;
    public ProductoService(AppDbContext db, ICifradoService cifrado)
    {
        _db = db;
        _cifrado = cifrado;
    }
    private ProductoDto Descifrada(ProductoDto dto)
    {
        if (dto.NotaInterna is not null ) dto.NotaInterna = _cifrado.Descifrar(dto.NotaInterna);
        return dto;
    }

    private static string? Normalizar (string? sku) =>
        string.IsNullOrWhiteSpace(sku) ? null : sku.Trim().ToUpperInvariant();

    private string? CifrarNotaInterna (string? nota) =>
    string.IsNullOrWhiteSpace(nota) ? null : _cifrado.Cifrar(nota);


    public async Task<PaginaDto<ProductoDto>> ListarAsync(int? categoriaId, PaginacionQuery paginacion)
    {
        var consulta = _db.Productos.AsNoTracking();

        if (categoriaId.HasValue)
        {
            consulta = consulta.Where(p => p.CategoriaId == categoriaId.Value);
        }

        var total = await consulta.CountAsync();
        var elementos = await consulta
            .OrderBy(p => p.Id)
            .Skip((paginacion.Pagina - 1) * paginacion.Tamano)
            .Take(paginacion.Tamano)
            .Select(ADto)
            .ToListAsync();
       foreach(var e in elementos) Descifrada(e);

        return new PaginaDto<ProductoDto>
        {
            Elementos = elementos,
            Pagina = paginacion.Pagina,
            Tamano = paginacion.Tamano,
            Total = total
        };
    }

    public async Task<ProductoDto?> ObtenerPorIdAsync(int id)
    {
       var dto = await _db.Productos
            .AsNoTracking()
            .Where(p => p.Id == id)
            .Select(ADto)
            .FirstOrDefaultAsync();
         return dto is null ? null : Descifrada(dto);
    }

    public async Task<ProductoDto?> CrearAsync(ProductoCrearDto dto)
    {
        if (!await _db.Categorias.AnyAsync(c => c.Id == dto.CategoriaId))
        {
            return null;
        }

        var producto = new Producto
        {
            Nombre = dto.Nombre,
            Precio = dto.Precio,
            Stock = dto.Stock,
            CategoriaId = dto.CategoriaId,
            Sku = Normalizar(dto.Sku),
            NotaInterna = CifrarNotaInterna(dto.NotaInterna)
        };

        _db.Productos.Add(producto);
        await _db.SaveChangesAsync();

        return await ObtenerPorIdAsync(producto.Id);
    }

    public async Task<ResultadoActualizacionProducto> ActualizarAsync(int id, ProductoCrearDto dto)
    {
        var producto = await _db.Productos.FindAsync(id);
        if (producto is null)
        {
            return ResultadoActualizacionProducto.NoEncontrado;
        }

        if (!await _db.Categorias.AnyAsync(c => c.Id == dto.CategoriaId))
        {
            return ResultadoActualizacionProducto.CategoriaInvalida;
        }

        producto.Nombre = dto.Nombre;
        producto.Precio = dto.Precio;
        producto.Stock = dto.Stock;
        producto.CategoriaId = dto.CategoriaId;
        producto.Sku = Normalizar(dto.Sku);
        producto.NotaInterna = CifrarNotaInterna(dto.NotaInterna);
        await _db.SaveChangesAsync();

        return ResultadoActualizacionProducto.Actualizado;
    }

    public async Task<bool> EliminarAsync(int id)
    {
        var producto = await _db.Productos.FindAsync(id);
        if (producto is null)
        {
            return false;
        }

        _db.Productos.Remove(producto);
        await _db.SaveChangesAsync();
        return true;
    }
}
