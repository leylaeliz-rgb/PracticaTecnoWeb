using System.ComponentModel.DataAnnotations;

namespace BackofficeApi.Dtos;

/// <summary>
/// Parámetros ?pagina=1&amp;tamano=10. [ApiController] devuelve 400 automáticamente si no son válidos.
/// </summary>
public class PaginacionQuery
{
    [Range(1, int.MaxValue, ErrorMessage = "La página debe ser 1 o mayor")]
    public int Pagina { get; set; } = 1;

    [Range(1, 50, ErrorMessage = "El tamaño debe estar entre 1 y 50")]
    public int Tamano { get; set; } = 10;
}

/// <summary>
/// Respuesta de un listado paginado: los elementos de la página y el total para armar la navegación.
/// </summary>
public class PaginaDto<T>
{
    public IReadOnlyList<T> Elementos { get; set; } = [];
    public int Pagina { get; set; }
    public int Tamano { get; set; }
    public int Total { get; set; }
    public int TotalPaginas => Total == 0 ? 0 : (int)Math.Ceiling(Total / (double)Tamano);
}
