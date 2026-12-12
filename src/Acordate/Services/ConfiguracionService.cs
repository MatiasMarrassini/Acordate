using Acordate.Models;
using Acordate.Storage;

namespace Acordate.Services;

/// <summary>Mantiene la configuración actual en memoria, la persiste y avisa cuando cambia.</summary>
public sealed class ConfiguracionService(IAlmacenConfiguracion almacen)
{
    public Configuracion Actual { get; private set; } = new();

    public event Action? Cambio;

    public async Task InicializarAsync() =>
        Actual = await almacen.CargarAsync() ?? new Configuracion();

    // Un guardado por vez: si no, dos cambios simultáneos (la sincronización con Google y un tag nuevo)
    // partirían de la misma configuración y el último pisaría al otro.
    private readonly SemaphoreSlim _escritura = new(1, 1);

    /// <summary>El cambio se aplica a la configuración vigente en el momento de guardar.</summary>
    public Task ActualizarAsync(Func<Configuracion, Configuracion> cambio) => GuardarAsync(cambio);

    public Task ReemplazarAsync(Configuracion nueva) => GuardarAsync(_ => nueva);

    private async Task GuardarAsync(Func<Configuracion, Configuracion> cambio)
    {
        await _escritura.WaitAsync();
        try
        {
            var nueva = cambio(Actual);
            // Primero guardar: si falla, la app sigue mostrando lo que realmente está guardado.
            await almacen.GuardarAsync(nueva);
            Actual = nueva;
        }
        finally
        {
            _escritura.Release();
        }
        Cambio?.Invoke();
    }
}
