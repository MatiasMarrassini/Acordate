using Acordate.Models;
using Acordate.Services;
using Acordate.Services.Sync;
using Acordate.Storage;
using Microsoft.Extensions.Time.Testing;

namespace Acordate.Tests.Services;

/// <summary>Sincronización con Drive, tarea 1: cada cambio deja su marca y cada borrado queda anotado.</summary>
public class MarcasSyncTests
{
    private static readonly DateTime Antes = new(2026, 12, 13, 9, 0, 0);
    private static readonly DateTime Ahora = new(2026, 12, 13, 10, 0, 0);

    private readonly FakeTimeProvider _tiempo = new(new DateTimeOffset(Ahora, TimeSpan.Zero));
    private readonly RepositorioEnMemoria<Recordatorio> _recordatorios = new();
    private readonly RepositorioEnMemoria<Nota> _notas = new();
    private readonly AlmacenSyncEnMemoria _almacen = new();
    private readonly RegistroBorrados _borrados;
    private readonly ConfiguracionService _cfg;
    private readonly RecordatoriosService _svcR;
    private readonly NotasService _svcN;
    private readonly EtiquetasService _svcE;

    public MarcasSyncTests()
    {
        _borrados = new RegistroBorrados(_almacen, _tiempo);
        _cfg = new ConfiguracionService(new AlmacenConfiguracionEnMemoria(), _tiempo, _borrados);
        _cfg.InicializarAsync().GetAwaiter().GetResult();
        _svcR = new RecordatoriosService(_recordatorios, _cfg, _tiempo, _borrados);
        _svcN = new NotasService(_notas, _tiempo, _borrados);
        _svcE = new EtiquetasService(_cfg, _svcR, _svcN);
    }

    private async Task<Recordatorio> Guardado()
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.General, "Banco", Antes);
        r.ActualizadoEn = Antes;
        r.ModificadoEn = Antes;
        await _recordatorios.GuardarAsync(r);
        return (await _recordatorios.ObtenerAsync(r.Id))!;
    }

    [Fact]
    public async Task GuardarRecordatorio_PoneModificadoEn()
    {
        var r = await Guardado();
        r.Titulo = "Banco Nación";

        await _svcR.GuardarAsync(r);

        Assert.Equal(Ahora, (await _recordatorios.ObtenerAsync(r.Id))!.ModificadoEn);
    }

    [Fact]
    public async Task TildarChecklist_PoneModificadoEn_PeroNoActualizadoEn()
    {
        var r = await Guardado();
        var item = new ItemChecklist { Id = Guid.NewGuid(), Texto = "DNI" };
        r.Checklist.Add(item);
        await _recordatorios.GuardarAsync(r);

        await _svcR.AlternarItemAsync(r.Id, item.Id);

        var guardado = (await _recordatorios.ObtenerAsync(r.Id))!;
        Assert.Equal(Antes, guardado.ActualizadoEn);
        Assert.Equal(Ahora, guardado.ModificadoEn);
    }

    [Fact]
    public async Task GuardarDesdeGoogle_SinContenido_NoTocaModificadoEn()
    {
        var r = await Guardado();
        r.GoogleEventId = "abc";

        await _svcR.GuardarDesdeGoogleAsync(r);

        Assert.Equal(Antes, (await _recordatorios.ObtenerAsync(r.Id))!.ModificadoEn);
    }

    [Fact]
    public async Task GuardarDesdeGoogle_ConContenido_LoActualiza()
    {
        var r = await Guardado();
        r.Titulo = "Movido en Google";

        await _svcR.GuardarDesdeGoogleAsync(r, contenidoCambio: true);

        Assert.Equal(Ahora, (await _recordatorios.ObtenerAsync(r.Id))!.ModificadoEn);
    }

    [Fact]
    public async Task BorrarRecordatorio_AnotaBorrado()
    {
        var r = await Guardado();

        await _svcR.BorrarDefinitivoAsync(r.Id);

        Assert.Equal(new Borrado(TipoBorrado.Recordatorio, r.Id, Ahora), Assert.Single((await _almacen.LeerAsync()).Borrados));
    }

    [Fact]
    public async Task DeshacerBorradoDeRecordatorio_QuitaElBorrado_YLoMarcaComoNuevo()
    {
        var r = await Guardado();
        await _svcR.BorrarDefinitivoAsync(r.Id);

        await _svcR.RestaurarAsync(r);

        Assert.Empty((await _almacen.LeerAsync()).Borrados);
        Assert.Equal(Ahora, (await _recordatorios.ObtenerAsync(r.Id))!.ModificadoEn);
    }

    [Fact]
    public async Task BorrarYDeshacerNota()
    {
        var n = _svcN.Nueva();
        n.Titulo = "Compras";
        await _svcN.GuardarAsync(n);
        Assert.Equal(Ahora, (await _notas.ObtenerAsync(n.Id))!.ModificadoEn);

        await _svcN.BorrarAsync(n.Id);
        Assert.Equal(TipoBorrado.Nota, Assert.Single((await _almacen.LeerAsync()).Borrados).Tipo);

        await _svcN.RestaurarAsync(n);
        Assert.Empty((await _almacen.LeerAsync()).Borrados);
    }

    [Fact]
    public async Task NotaVaciada_AnotaBorrado()
    {
        var n = _svcN.Nueva();
        n.Titulo = "Compras";
        await _svcN.GuardarAsync(n);

        n.Titulo = "";
        await _svcN.GuardarAsync(n);

        Assert.Equal(new Borrado(TipoBorrado.Nota, n.Id, Ahora), Assert.Single((await _almacen.LeerAsync()).Borrados));
    }

    [Fact]
    public async Task BorrarEtiqueta_AnotaBorrado()
    {
        var e = (await _svcE.ObtenerOCrearAsync("Facultad"))!;

        await _svcE.BorrarAsync(e.Id);

        Assert.Equal(new Borrado(TipoBorrado.Etiqueta, e.Id, Ahora), Assert.Single((await _almacen.LeerAsync()).Borrados));
    }

    [Fact]
    public async Task EtiquetaNueva_TieneModificadoEn()
    {
        var e = (await _svcE.ObtenerOCrearAsync("Facultad"))!;

        Assert.Equal(Ahora, _cfg.Actual.Etiquetas.Single(x => x.Id == e.Id).ModificadoEn);
    }

    [Fact]
    public async Task BorrarPlantilla_AnotaBorrado()
    {
        var p = new Plantilla { Nombre = "Banco" };
        await _cfg.ActualizarAsync(c => c with { Plantillas = [p] });

        await _cfg.ActualizarAsync(c => c with { Plantillas = [] });

        Assert.Equal(new Borrado(TipoBorrado.Plantilla, p.Id, Ahora), Assert.Single((await _almacen.LeerAsync()).Borrados));
    }

    [Fact]
    public async Task CambiarTema_PoneModificadoEnDeConfiguracion()
    {
        await _cfg.ActualizarAsync(c => c with { Tema = Tema.Oscuro });

        Assert.Equal(Ahora, _cfg.Actual.ModificadoEn);
    }

    [Fact]
    public async Task CambiarGoogleConectado_NoTocaModificadoEn()
    {
        await _cfg.ActualizarAsync(c => c with { GoogleConectado = true, SyncTokenAcordate = "x" });

        Assert.Equal(default, _cfg.Actual.ModificadoEn);
    }
}
