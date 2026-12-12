using Acordate.Models;
using Acordate.Services;
using Acordate.Storage;
using Microsoft.Extensions.Time.Testing;

namespace Acordate.Tests.Services;

public class EtiquetasServiceTests
{
    private readonly FakeTimeProvider _tiempo = new(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));
    private readonly RepositorioEnMemoria<Recordatorio> _recordatorios = new();
    private readonly RepositorioEnMemoria<Nota> _notas = new();
    private readonly ConfiguracionService _cfg = new(new AlmacenConfiguracionEnMemoria());
    private readonly RecordatoriosService _svcR;
    private readonly NotasService _svcN;
    private readonly EtiquetasService _svc;

    public EtiquetasServiceTests()
    {
        _cfg.InicializarAsync().GetAwaiter().GetResult();
        _svcR = new RecordatoriosService(_recordatorios, _cfg, _tiempo);
        _svcN = new NotasService(_notas, _tiempo);
        _svc = new EtiquetasService(_cfg, _recordatorios, _notas, _svcR, _svcN);
    }

    [Fact]
    public async Task ObtenerOCrear_CreaConColorDeLaPaleta()
    {
        var e = await _svc.ObtenerOCrearAsync("  Facultad ");

        Assert.NotNull(e);
        Assert.Equal("Facultad", e!.Nombre);
        Assert.Equal(EtiquetasService.Paleta[0], e.Color);
        Assert.Equal(e, Assert.Single(_cfg.Actual.Etiquetas));
    }

    [Fact]
    public async Task ObtenerOCrear_SinDistinguirMayusculasNiTildes()
    {
        var a = await _svc.ObtenerOCrearAsync("Facultad");
        var b = await _svc.ObtenerOCrearAsync("FACULTÁD");

        Assert.Equal(a!.Id, b!.Id);
        Assert.Equal("Facultad", b.Nombre);
        Assert.Single(_svc.Todas);
        Assert.Equal(a.Id, _svc.Buscar("facultad")!.Id);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("1234567890123456789012345678901")]
    public async Task ObtenerOCrear_NombreInvalido_Null(string nombre)
    {
        Assert.Null(await _svc.ObtenerOCrearAsync(nombre));
        Assert.Empty(_svc.Todas);
    }

    [Fact]
    public async Task ColorNuevo_ElMenosUsado()
    {
        var a = await _svc.ObtenerOCrearAsync("A");
        var b = await _svc.ObtenerOCrearAsync("B");
        await _svc.CambiarColorAsync(b!.Id, EtiquetasService.Paleta[0]);   // dos con el primer color

        var c = await _svc.ObtenerOCrearAsync("C");

        Assert.Equal(EtiquetasService.Paleta[1], c!.Color);
    }

    [Fact]
    public async Task Renombrar_Cambia()
    {
        var e = await _svc.ObtenerOCrearAsync("Facu");

        Assert.True(await _svc.RenombrarAsync(e!.Id, "Facultad"));

        Assert.Equal("Facultad", _svc.Obtener(e.Id)!.Nombre);
    }

    [Fact]
    public async Task Renombrar_NombreRepetido_NoCambia()
    {
        var a = await _svc.ObtenerOCrearAsync("Casa");
        var b = await _svc.ObtenerOCrearAsync("Facultad");

        Assert.False(await _svc.RenombrarAsync(b!.Id, "casa"));
        Assert.False(await _svc.RenombrarAsync(b.Id, " "));

        Assert.Equal("Facultad", _svc.Obtener(b.Id)!.Nombre);
        Assert.True(await _svc.RenombrarAsync(a!.Id, "CASA"));   // el mismo tag con otras mayúsculas sí
        Assert.Equal("CASA", _svc.Obtener(a.Id)!.Nombre);
    }

    [Fact]
    public async Task Borrar_LoSacaDeTodo()
    {
        var e = await _svc.ObtenerOCrearAsync("Facultad");
        var otra = await _svc.ObtenerOCrearAsync("Casa");
        var r = RecordatorioFactory.Crear(TipoRecordatorio.General, "Examen", _tiempo.GetLocalNow().DateTime);
        r.Etiquetas = [e!.Id, otra!.Id];
        await _recordatorios.GuardarAsync(r);
        await _notas.GuardarAsync(new Nota { Id = Guid.NewGuid(), Titulo = "Cap 3", Etiquetas = [e.Id] });
        var avisos = 0;
        _svcR.Cambio += () => avisos++;
        _svcN.Cambio += () => avisos++;

        await _svc.BorrarAsync(e.Id);

        Assert.Null(_svc.Obtener(e.Id));
        Assert.Equal([otra.Id], (await _recordatorios.ObtenerAsync(r.Id))!.Etiquetas);
        Assert.Empty(Assert.Single(await _notas.ObtenerTodosAsync()).Etiquetas);
        Assert.Equal(2, avisos);
    }

    [Fact]
    public async Task Sugerir_ContieneYExcluye()
    {
        var facu = await _svc.ObtenerOCrearAsync("Facultad");
        await _svc.ObtenerOCrearAsync("Fácil");
        await _svc.ObtenerOCrearAsync("Casa");

        Assert.Equal(["Fácil", "Facultad"], _svc.Sugerir("fa", []).Select(e => e.Nombre));
        Assert.Equal(["Fácil"], _svc.Sugerir("fa", [facu!.Id]).Select(e => e.Nombre));
        Assert.Equal(3, _svc.Sugerir("", []).Count);
    }

    [Fact]
    public async Task ContarUsos()
    {
        var e = await _svc.ObtenerOCrearAsync("Facultad");
        var r = RecordatorioFactory.Crear(TipoRecordatorio.General, "Examen", _tiempo.GetLocalNow().DateTime);
        r.Etiquetas = [e!.Id];
        r.Archivado = true;
        await _recordatorios.GuardarAsync(r);
        await _notas.GuardarAsync(new Nota { Id = Guid.NewGuid(), Etiquetas = [e.Id] });
        await _notas.GuardarAsync(new Nota { Id = Guid.NewGuid() });

        Assert.Equal(2, await _svc.ContarUsosAsync(e.Id));
    }
}
