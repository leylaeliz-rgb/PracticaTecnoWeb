using BackofficeApi.Dtos;
using Microsoft.AspNetCore.Mvc;

namespace BackofficeApi.Services;
public interface IUsuarioService
{
    Task<IEnumerable<UsuarioDto>> ListarAsync();
    Task<UsuarioDto?> ObtenerPorIdAsync(int id);
    Task<UsuarioDto?> CrearAsync(UsuarioCrearDto dto);
    Task<bool> ActualizarNumeroAsync(string telefono, int id);
    Task<IActionResult> EliminarAsync(int id);
}
