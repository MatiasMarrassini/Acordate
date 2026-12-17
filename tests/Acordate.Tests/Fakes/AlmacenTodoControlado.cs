using Acordate.Models;
using Acordate.Storage;

namespace Acordate.Tests.Fakes;

/// <summary>Almacén del To do para simular una lectura lenta (se libera a mano) o que falle.</summary>
public sealed class AlmacenTodoControlado(IAlmacenTodo real) : IAlmacenTodo
{
    public TaskCompletionSource? Freno { get; set; }
    public bool Fallar { get; set; }

    public async Task<EstadoTodo?> CargarAsync()
    {
        if (Fallar) throw new InvalidOperationException("IndexedDB no disponible");
        var leido = await real.CargarAsync();
        if (Freno is { } f) await f.Task;
        return leido;
    }

    public Task GuardarAsync(EstadoTodo estado) => real.GuardarAsync(estado);
    public Task BorrarAsync() => real.BorrarAsync();
}
