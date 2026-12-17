using System.Text.Json;
using Acordate.Models;

namespace Acordate.Storage;

/// <summary>Para las pruebas: guarda una copia (como IndexedDB), así dos servicios no comparten la misma instancia.</summary>
public sealed class AlmacenTodoEnMemoria : IAlmacenTodo
{
    private string? _json;

    public Task<EstadoTodo?> CargarAsync() =>
        Task.FromResult(_json is null ? null : JsonSerializer.Deserialize<EstadoTodo>(_json));

    public Task GuardarAsync(EstadoTodo estado) { _json = JsonSerializer.Serialize(estado); return Task.CompletedTask; }

    public Task BorrarAsync() { _json = null; return Task.CompletedTask; }
}
