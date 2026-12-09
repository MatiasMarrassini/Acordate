using Acordate.Models;

namespace Acordate.Services;

public static class TemaResolver
{
    public static bool EsOscuro(Tema tema, bool sistemaOscuro) => tema switch
    {
        Tema.Claro => false,
        Tema.Oscuro => true,
        _ => sistemaOscuro,
    };
}

/// <summary>Preferencia de color del sistema operativo (prefers-color-scheme).</summary>
public interface IPreferenciaSistema
{
    Task<bool> EsOscuroAsync();
    Task SuscribirAsync(Func<bool, Task> alCambiar);
}

/// <summary>Aplica el tema al documento (clase <c>tema-oscuro</c> en &lt;html&gt;).</summary>
public interface ITemaDom
{
    Task AplicarAsync(bool esOscuro);
}

/// <summary>Decide si la app se ve en oscuro según la configuración y el sistema, y lo mantiene al día.</summary>
public sealed class TemaService(ConfiguracionService cfg, IPreferenciaSistema sistema, ITemaDom dom)
{
    private bool _sistemaOscuro;

    public bool EsOscuro { get; private set; }

    public event Action? Cambio;

    public async Task InicializarAsync()
    {
        _sistemaOscuro = await sistema.EsOscuroAsync();
        EsOscuro = TemaResolver.EsOscuro(cfg.Actual.Tema, _sistemaOscuro);
        await dom.AplicarAsync(EsOscuro);

        cfg.Cambio += () => _ = RecalcularAsync();
        await sistema.SuscribirAsync(oscuro =>
        {
            _sistemaOscuro = oscuro;
            return RecalcularAsync();
        });
    }

    private async Task RecalcularAsync()
    {
        var nuevo = TemaResolver.EsOscuro(cfg.Actual.Tema, _sistemaOscuro);
        if (nuevo == EsOscuro) return;
        EsOscuro = nuevo;
        Cambio?.Invoke();
        await dom.AplicarAsync(nuevo);
    }
}
