using Acordate.Models;
using Acordate.Services;
using Acordate.Storage;
using Acordate.Tests.Fakes;

namespace Acordate.Tests.Services;

/// <summary>Landing, tarea 4: cuándo aparece la bienvenida y qué guarda.</summary>
public class BienvenidaServiceTests
{
    private readonly RepositorioEnMemoria<Recordatorio> _recordatorios = new();
    private readonly RepositorioEnMemoria<Nota> _notas = new();
    private readonly AlmacenSyncEnMemoria _sync = new();
    private readonly ConfiguracionService _cfg = new(new AlmacenConfiguracionEnMemoria());
    private readonly BienvenidaService _svc;

    public BienvenidaServiceTests()
    {
        _cfg.InicializarAsync().GetAwaiter().GetResult();
        _svc = new BienvenidaService(_cfg, _recordatorios, _notas, _sync);
    }

    [Fact]
    public async Task DebeMostrar_DispositivoNuevo() => Assert.True(await _svc.DebeMostrarAsync());

    [Fact]
    public async Task NoMuestra_ConRecordatorios()
    {
        await _recordatorios.GuardarAsync(new Recordatorio { Id = Guid.NewGuid(), Titulo = "x" });
        Assert.False(await _svc.DebeMostrarAsync());
    }

    [Fact]
    public async Task NoMuestra_ConNotas()
    {
        await _notas.GuardarAsync(new Nota { Id = Guid.NewGuid(), Titulo = "x" });
        Assert.False(await _svc.DebeMostrarAsync());
    }

    [Fact]
    public async Task NoMuestra_ConNombre()
    {
        await _cfg.ActualizarAsync(c => c with { NombreUsuario = "Ana" });
        Assert.False(await _svc.DebeMostrarAsync());
    }

    [Fact]
    public async Task NoMuestra_ConSesionDeGoogle()
    {
        await _sync.GuardarAsync(new EstadoSync { Activa = true, Cuenta = "yo@example.com" });
        Assert.False(await _svc.DebeMostrarAsync());
    }

    [Fact]
    public async Task NoMuestra_SiYaSeCompleto()
    {
        await _svc.CompletarAsync(null);
        Assert.False(await _svc.DebeMostrarAsync());
    }

    [Fact]
    public async Task Completar_GuardaNombreRecortadoYMarca()
    {
        await _svc.CompletarAsync("  Lucía ");
        Assert.Equal("Lucía", _cfg.Actual.NombreUsuario);
        Assert.True(_cfg.Actual.BienvenidaCompletada);
    }

    [Fact]
    public async Task Completar_SinNombre_NoPisaElNombre()
    {
        await _cfg.ActualizarAsync(c => c with { NombreUsuario = "Ana" });
        await _svc.CompletarAsync(null);
        Assert.Equal("Ana", _cfg.Actual.NombreUsuario);
    }

    [Fact]
    public async Task Restablecer_VuelveLaBienvenida()
    {
        await _svc.CompletarAsync("Lucía");
        await _cfg.RestablecerAsync();
        Assert.True(await _svc.DebeMostrarAsync());
    }

    [Theory]
    [InlineData("google", PasoBienvenida.Google)]
    [InlineData("invitado", PasoBienvenida.Invitado)]
    [InlineData("otra", PasoBienvenida.Elegir)]
    [InlineData(null, PasoBienvenida.Elegir)]
    public void PasoDesde(string? empezar, PasoBienvenida paso) => Assert.Equal(paso, BienvenidaService.PasoDesde(empezar));
}
