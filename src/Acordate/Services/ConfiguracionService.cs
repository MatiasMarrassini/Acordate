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

    public Task ActualizarAsync(Func<Configuracion, Configuracion> cambio) =>
        ReemplazarAsync(cambio(Actual));

    public async Task ReemplazarAsync(Configuracion nueva)
    {
        // Primero guardar: si falla, la app sigue mostrando lo que realmente está guardado.
        await almacen.GuardarAsync(nueva);
        Actual = nueva;
        Cambio?.Invoke();
    }
}
