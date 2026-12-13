using Acordate.Models;
using Acordate.Services.Sync;
using Acordate.Storage;

namespace Acordate.Services;

/// <summary>Mantiene la configuración actual en memoria, la persiste y avisa cuando cambia.</summary>
public sealed class ConfiguracionService(IAlmacenConfiguracion almacen, TimeProvider? tiempo = null, RegistroBorrados? borrados = null)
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

    /// <summary>Lo usa la sincronización con Drive: guarda tal cual, sin marcas de cambio ni borrados.</summary>
    public Task ReemplazarDesdeSyncAsync(Func<Configuracion, Configuracion> cambio) => GuardarAsync(cambio, marcar: false);

    /// <summary>«Borrar todos los datos»: vuelve a la configuración inicial sin marcarla como cambio (así no pisa la de Drive).</summary>
    public Task RestablecerAsync() => GuardarAsync(_ => new Configuracion(), marcar: false);

    private async Task GuardarAsync(Func<Configuracion, Configuracion> cambio, bool marcar = true)
    {
        List<Borrado> borradas = [];
        await _escritura.WaitAsync();
        try
        {
            var nueva = cambio(Actual);
            // Las marcas para Drive van en UTC: dos dispositivos en zonas distintas comparan bien.
            if (marcar && tiempo is not null) nueva = Marcar(Actual, nueva, tiempo.GetUtcNow().UtcDateTime, borradas);
            // Primero guardar: si falla, la app sigue mostrando lo que realmente está guardado.
            await almacen.GuardarAsync(nueva);
            Actual = nueva;
        }
        finally
        {
            _escritura.Release();
        }
        if (borrados is not null)
            foreach (var b in borradas) await borrados.AnotarAsync(b.Tipo, b.Id);
        Cambio?.Invoke();
    }

    // Sincronización con Drive: marca lo que cambió (tags, plantillas y la parte que viaja) y junta lo que se borró.
    private static Configuracion Marcar(Configuracion antes, Configuracion despues, DateTime ahora, List<Borrado> borradas)
    {
        var etiquetas = despues.Etiquetas
            .Select(e => antes.Etiquetas.FirstOrDefault(x => x.Id == e.Id) is { } previa && previa with { ModificadoEn = e.ModificadoEn } == e
                ? e : e with { ModificadoEn = ahora })
            .ToList();
        var plantillas = despues.Plantillas
            .Select(p => antes.Plantillas.FirstOrDefault(x => x.Id == p.Id) is { } previa && previa with { ModificadoEn = p.ModificadoEn } == p
                ? p : p with { ModificadoEn = ahora })
            .ToList();
        borradas.AddRange(antes.Etiquetas.Where(e => despues.Etiquetas.All(x => x.Id != e.Id)).Select(e => new Borrado(TipoBorrado.Etiqueta, e.Id, ahora)));
        borradas.AddRange(antes.Plantillas.Where(p => despues.Plantillas.All(x => x.Id != p.Id)).Select(p => new Borrado(TipoBorrado.Plantilla, p.Id, ahora)));

        var marcada = despues with
        {
            Etiquetas = etiquetas.SequenceEqual(despues.Etiquetas) ? despues.Etiquetas : etiquetas,
            Plantillas = plantillas.SequenceEqual(despues.Plantillas) ? despues.Plantillas : plantillas,
        };
        return ConfigViajera.Cambio(antes, marcada) ? marcada with { ModificadoEn = ahora } : marcada;
    }
}
