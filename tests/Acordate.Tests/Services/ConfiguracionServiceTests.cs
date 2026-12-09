using Acordate.Models;
using Acordate.Services;
using Acordate.Storage;

namespace Acordate.Tests.Services;

public class ConfiguracionServiceTests
{
    [Fact]
    public async Task Inicializar_SinConfiguracionGuardada_UsaValoresPorDefecto()
    {
        var svc = new ConfiguracionService(new AlmacenConfiguracionEnMemoria());
        await svc.InicializarAsync();

        Assert.Equal(7, svc.Actual.DiasHastaArchivar);
        Assert.Equal(new TimeOnly(9, 0), svc.Actual.HoraAvisoTodoElDia);
        Assert.Equal(Tema.Sistema, svc.Actual.Tema);
        Assert.Equal(VistaInicio.DosSemanas, svc.Actual.VistaInicio);
        Assert.False(svc.Actual.BarraLateralFijada);
        Assert.Equal("", svc.Actual.NombreUsuario);
    }

    [Fact]
    public async Task Actualizar_PersisteYSobreviveAUnaNuevaInstancia()
    {
        var almacen = new AlmacenConfiguracionEnMemoria();
        var a = new ConfiguracionService(almacen);
        await a.InicializarAsync();
        await a.ActualizarAsync(c => c with { BarraLateralFijada = true });

        var b = new ConfiguracionService(almacen);
        await b.InicializarAsync();

        Assert.True(b.Actual.BarraLateralFijada);
    }

    [Fact]
    public async Task Actualizar_DisparaCambio()
    {
        var svc = new ConfiguracionService(new AlmacenConfiguracionEnMemoria());
        await svc.InicializarAsync();
        var cambios = 0;
        svc.Cambio += () => cambios++;

        await svc.ActualizarAsync(c => c with { NombreUsuario = "Matías" });

        Assert.Equal(1, cambios);
    }
}
