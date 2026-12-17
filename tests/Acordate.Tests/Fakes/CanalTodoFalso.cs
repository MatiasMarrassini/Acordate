using Acordate.Services;

namespace Acordate.Tests.Fakes;

/// <summary>Canal entre pestañas de mentira: cuenta los avisos y deja simular un cambio hecho en otra pestaña.</summary>
public sealed class CanalTodoFalso : ICanalTodo
{
    private Func<Task>? _alCambiarAfuera;
    public int Avisos { get; private set; }

    public Task EscucharAsync(Func<Task> alCambiarAfuera) { _alCambiarAfuera = alCambiarAfuera; return Task.CompletedTask; }
    public Task AvisarAsync() { Avisos++; return Task.CompletedTask; }
    public Task CambiarAfueraAsync() => _alCambiarAfuera?.Invoke() ?? Task.CompletedTask;
}
