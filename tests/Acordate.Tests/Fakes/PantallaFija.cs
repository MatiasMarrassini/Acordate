using Acordate.Services;

namespace Acordate.Tests.Fakes;

/// <summary>Una pantalla de compu o de celular fija, que el test puede cambiar.</summary>
public sealed class PantallaFija(bool esCelular = false) : IPantalla
{
    public bool EsCelular { get; private set; } = esCelular;
    public event Action? Cambio;
    public Task InicializarAsync() => Task.CompletedTask;

    public void Cambiar(bool esCelular)
    {
        EsCelular = esCelular;
        Cambio?.Invoke();
    }
}
