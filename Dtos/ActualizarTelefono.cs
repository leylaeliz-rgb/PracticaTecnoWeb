using System.ComponentModel.DataAnnotations;


namespace BackofficeApi.Dtos
{
    public class ActualizarTelefono
    {
        [Required(ErrorMessage = "El telefono es obligatorio")]
        [StringLength(20)]
        public string Telefono { get; set; } = string.Empty;
    }
}
