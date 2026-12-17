using Acordate.Models;
using Microsoft.JSInterop;

namespace Acordate.Storage;

/// <summary>Guarda el To do en el store "config", con la clave "todo-hoy" (fuera del backup, como la IA).</summary>
public sealed class AlmacenTodoIndexedDb(ModuloDb modulo) : IAlmacenTodo
{
    private const string Clave = "todo-hoy";

    public async Task<EstadoTodo?> CargarAsync() =>
        await (await modulo.ObtenerAsync()).InvokeAsync<EstadoTodo?>("getEstado", Clave);

    public async Task GuardarAsync(EstadoTodo estado) =>
        await (await modulo.ObtenerAsync()).InvokeVoidAsync("putEstado", Clave, estado);

    public async Task BorrarAsync() =>
        await (await modulo.ObtenerAsync()).InvokeVoidAsync("deleteEstado", Clave);
}
