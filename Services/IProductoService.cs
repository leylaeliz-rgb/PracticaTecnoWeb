using BackofficeApi.Dtos;

namespace BackofficeApi.Services;

public enum ResultadoActualizacionProducto
{
    Actualizado,
    NoEncontrado,
    CategoriaInvalida
}

public interface IProductoService
{
    Task<PaginaDto<ProductoDto>> ListarAsync(int? categoriaId, PaginacionQuery paginacion);
    Task<ProductoDto?> ObtenerPorIdAsync(int id);
    Task<ProductoDto?> CrearAsync(ProductoCrearDto dto);
    Task<ResultadoActualizacionProducto> ActualizarAsync(int id, ProductoCrearDto dto);
    Task<bool> EliminarAsync(int id);
}
