using Acordate.Models;
using Acordate.Services;
using Acordate.Storage;
using Microsoft.Extensions.Time.Testing;

namespace Acordate.Tests.Services;

/// <summary>Dos guardados de la configuración a la vez (por ejemplo, la sincronización con Google y un tag nuevo).</summary>
public class ConfiguracionConcurrenciaTests
{
    /// <summary>Un almacén cuyo primer guardado espera hasta que el test lo suelta.</summary>
    private sealed class AlmacenLento : IAlmacenConfiguracion
    {
        public readonly TaskCompletionSource Soltar = new();
        private int _guardados;
        public Configuracion? Guardada { get; private set; }

        public Task<Configuracion?> CargarAsync() => Task.FromResult<Configuracion?>(null);

        public async Task GuardarAsync(Configuracion c)
        {
            if (Interlocked.Increment(ref _guardados) == 1) await Soltar.Task;
            Guardada = c;
        }
    }

    [Fact]
    public async Task ActualizarAsync_AlMismoTiempo_NoPierdeCambios()
    {
        var almacen = new AlmacenLento();
        var cfg = new ConfiguracionService(almacen);
        await cfg.InicializarAsync();

        var tag = cfg.ActualizarAsync(c => c with { Etiquetas = [new Etiqueta(Guid.NewGuid(), "Facultad", "rojo")] });
        var sync = cfg.ActualizarAsync(c => c with { SyncTokenAcordate = "token" });
        almacen.Soltar.SetResult();
        await Task.WhenAll(tag, sync);

        Assert.Equal(("token", 1), (cfg.Actual.SyncTokenAcordate, cfg.Actual.Etiquetas.Count));
        Assert.Equal(("token", 1), (almacen.Guardada!.SyncTokenAcordate, almacen.Guardada.Etiquetas.Count));
    }

    [Fact]
    public async Task ObtenerOCrear_DobleClick_UnSoloTag()
    {
        var almacen = new AlmacenLento();
        var cfg = new ConfiguracionService(almacen);
        await cfg.InicializarAsync();
        var tiempo = new FakeTimeProvider();
        var svc = new EtiquetasService(cfg, new RecordatoriosService(new RepositorioEnMemoria<Recordatorio>(), cfg, tiempo),
            new NotasService(new RepositorioEnMemoria<Nota>(), tiempo));

        var a = svc.ObtenerOCrearAsync("Facultad");
        var b = svc.ObtenerOCrearAsync("facultad");
        almacen.Soltar.SetResult();

        Assert.Equal((await a)!.Id, (await b)!.Id);
        Assert.Single(cfg.Actual.Etiquetas);
    }
}
