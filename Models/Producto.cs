namespace BackofficeApi.Models;

public class Producto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public decimal Precio { get; set; }
    public int Stock { get; set; }

    public int CategoriaId { get; set; }
    public Categoria? Categoria { get; set; }

    public string Sku { get; set; } = string.Empty;
    public string NotaInterna { get; set; } = string.Empty;
}
