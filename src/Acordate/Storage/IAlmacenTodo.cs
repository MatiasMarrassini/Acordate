using Acordate.Models;

namespace Acordate.Storage;

/// <summary>Dónde se guarda el «To do de hoy»: solo en este dispositivo (fuera del backup y de Drive).</summary>
public interface IAlmacenTodo
{
    Task<EstadoTodo?> CargarAsync();
    Task GuardarAsync(EstadoTodo estado);
    Task BorrarAsync();
}
