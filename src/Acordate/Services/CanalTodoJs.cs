using Microsoft.JSInterop;

namespace Acordate.Services;

/// <summary>Avisa a las otras pestañas (o a la app instalada) que cambió el To do, para que no se pisen.</summary>
public interface ICanalTodo
{
    /// <summary>Llama a <paramref name="alCambiarAfuera"/> cuando otra pestaña cambia el To do o se vuelve a esta.</summary>
    Task EscucharAsync(Func<Task> alCambiarAfuera);
    Task AvisarAsync();
}

public sealed class CanalTodoJs(IJSRuntime js) : ICanalTodo
{
    private Task<IJSObjectReference>? _modulo;
    private DotNetObjectReference<CanalTodoJs>? _ref;
    private Func<Task>? _alCambiarAfuera;

    private Task<IJSObjectReference> Modulo() =>
        _modulo ??= js.InvokeAsync<IJSObjectReference>("import", "./js/acordate-todo.js").AsTask();

    public async Task EscucharAsync(Func<Task> alCambiarAfuera)
    {
        _alCambiarAfuera = alCambiarAfuera;
        _ref ??= DotNetObjectReference.Create(this);
        await (await Modulo()).InvokeVoidAsync("escuchar", _ref);
    }

    public async Task AvisarAsync() => await (await Modulo()).InvokeVoidAsync("avisar");

    [JSInvokable]
    public Task CambioAfuera() => _alCambiarAfuera?.Invoke() ?? Task.CompletedTask;
}
