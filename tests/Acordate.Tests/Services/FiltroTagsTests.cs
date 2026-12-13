using Acordate.Models;
using Acordate.Services;
using Acordate.Storage;
using Microsoft.Extensions.Time.Testing;

namespace Acordate.Tests.Services;

public class FiltroTagsTests
{
    private static readonly Guid A = Guid.NewGuid(), B = Guid.NewGuid(), C = Guid.NewGuid();

    [Fact]
    public void Vacio_CoincideConTodo()
    {
        Assert.True(FiltroTags.Ninguno.Coincide([]));
        Assert.True(FiltroTags.Ninguno.Coincide([A]));
    }

    [Fact]
    public void Cualquiera_AlcanzaConUna()
    {
        var f = new FiltroTags([A, B]);
        Assert.True(f.Coincide([B, C]));
        Assert.False(f.Coincide([C]));
    }

    [Fact]
    public void Todas_PideLasDos()
    {
        var f = new FiltroTags([A, B], Todas: true);
        Assert.True(f.Coincide([A, B, C]));
        Assert.False(f.Coincide([A]));
    }

    [Fact]
    public async Task Aplicable_IgnoraLasBorradas()
    {
        var cfg = new ConfiguracionService(new AlmacenConfiguracionEnMemoria());
        await cfg.InicializarAsync();
        var tiempo = new FakeTimeProvider();
        var svc = new EtiquetasService(cfg, new RecordatoriosService(new RepositorioEnMemoria<Recordatorio>(), cfg, tiempo),
            new NotasService(new RepositorioEnMemoria<Nota>(), tiempo));
        var facu = (await svc.ObtenerOCrearAsync("Facultad"))!;

        var f = new FiltroTags([facu.Id, Guid.NewGuid()], Todas: true).Aplicable(svc);

        Assert.Equal([facu.Id], f.Ids);
        Assert.True(f.Coincide([facu.Id]));
    }
}
