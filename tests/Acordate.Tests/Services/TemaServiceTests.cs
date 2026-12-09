using Acordate.Models;
using Acordate.Services;
using Acordate.Storage;

namespace Acordate.Tests.Services;

public class TemaServiceTests
{
    [Theory]
    [InlineData(Tema.Claro, true, false)]
    [InlineData(Tema.Oscuro, false, true)]
    [InlineData(Tema.Sistema, true, true)]
    [InlineData(Tema.Sistema, false, false)]
    public void Resolver(Tema tema, bool sistemaOscuro, bool esperado) =>
        Assert.Equal(esperado, TemaResolver.EsOscuro(tema, sistemaOscuro));

    [Fact]
    public async Task TemaSistema_SigueElCambioDelSistemaSinRecargar()
    {
        var sistema = new PreferenciaSistemaFalsa(oscuro: false);
        var dom = new TemaDomFalso();
        var cfg = new ConfiguracionService(new AlmacenConfiguracionEnMemoria());
        await cfg.InicializarAsync();
        var tema = new TemaService(cfg, sistema, dom);
        await tema.InicializarAsync();
        Assert.False(tema.EsOscuro);

        await sistema.SimularCambio(true);

        Assert.True(tema.EsOscuro);
        Assert.True(dom.UltimoAplicado);
    }

    [Fact]
    public async Task CambiarConfiguracionAOscuro_ActualizaYDisparaCambio()
    {
        var dom = new TemaDomFalso();
        var cfg = new ConfiguracionService(new AlmacenConfiguracionEnMemoria());
        await cfg.InicializarAsync();
        var tema = new TemaService(cfg, new PreferenciaSistemaFalsa(oscuro: false), dom);
        await tema.InicializarAsync();
        var cambios = 0;
        tema.Cambio += () => cambios++;

        await cfg.ActualizarAsync(c => c with { Tema = Tema.Oscuro });

        Assert.True(tema.EsOscuro);
        Assert.Equal(1, cambios);
        Assert.True(dom.UltimoAplicado);
    }
}

internal sealed class PreferenciaSistemaFalsa(bool oscuro) : IPreferenciaSistema
{
    private Func<bool, Task>? _alCambiar;

    public Task<bool> EsOscuroAsync() => Task.FromResult(oscuro);

    public Task SuscribirAsync(Func<bool, Task> alCambiar)
    {
        _alCambiar = alCambiar;
        return Task.CompletedTask;
    }

    public Task SimularCambio(bool nuevo)
    {
        oscuro = nuevo;
        return _alCambiar?.Invoke(nuevo) ?? Task.CompletedTask;
    }
}

internal sealed class TemaDomFalso : ITemaDom
{
    public bool? UltimoAplicado { get; private set; }

    public Task AplicarAsync(bool esOscuro)
    {
        UltimoAplicado = esOscuro;
        return Task.CompletedTask;
    }
}
