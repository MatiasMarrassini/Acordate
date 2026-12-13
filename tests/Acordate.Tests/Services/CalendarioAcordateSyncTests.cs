using Acordate.Models;
using Acordate.Services;
using Acordate.Services.Google;
using Acordate.Storage;
using Acordate.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace Acordate.Tests.Services;

public class CalendarioAcordateSyncTests
{
    private readonly FakeTimeProvider _tiempo = new(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));
    private readonly RepositorioEnMemoria<Recordatorio> _repo = new();
    private readonly ConfiguracionService _cfg = new(new AlmacenConfiguracionEnMemoria());
    private readonly RecordatoriosService _recordatorios;
    private readonly ClienteGoogleFalso _cliente;
    private readonly CalendarioAcordateSync _sync;

    public CalendarioAcordateSyncTests()
    {
        _cfg.InicializarAsync().GetAwaiter().GetResult();
        _recordatorios = new RecordatoriosService(_repo, _cfg, _tiempo);
        _cliente = new ClienteGoogleFalso(_tiempo);
        _sync = new CalendarioAcordateSync(_cliente, _repo, _recordatorios, _cfg, _tiempo);
    }

    private Task Sync() => _sync.SincronizarAsync(_cliente.ListaCalendarios);
    private string CalId => _cfg.Actual.CalendarioAcordateId!;
    private Recordatorio R(Guid id) => _repo.ObtenerAsync(id).GetAwaiter().GetResult()!;
    private void Despues(int minutos = 1) => _tiempo.Advance(TimeSpan.FromMinutes(minutos));

    private async Task<Recordatorio> Importante(string titulo = "Banco")
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Importante, titulo, _tiempo.GetLocalNow().DateTime);
        r.Fecha = new DateOnly(2026, 12, 10);
        r.Hora = new TimeOnly(15, 30);
        await _recordatorios.CrearAsync(r);
        return r;
    }

    [Fact]
    public async Task PrimeraVez_CreaElCalendarioUnaSolaVez()
    {
        await Sync();
        await Sync();
        Assert.Equal(1, _cliente.CalendariosCreados);
        Assert.NotNull(_cfg.Actual.CalendarioAcordateId);
    }

    [Fact]
    public async Task YaExisteUnoPropio_LoReusa()
    {
        _cliente.ListaCalendarios.Add(new CalendarioGoogle("cal-a", "Acordate", null, false, EsPropietario: true));
        await Sync();
        Assert.Equal(0, _cliente.CalendariosCreados);
        Assert.Equal("cal-a", CalId);
    }

    [Fact]
    public async Task Mandar_ImportanteNuevo_LoCreaYQuedaAlDia()
    {
        var r = await Importante();
        await Sync();

        var guardado = R(r.Id);
        Assert.NotNull(guardado.GoogleEventId);
        Assert.Equal("Banco", _cliente.Escritos[CalId][guardado.GoogleEventId!].Titulo);
        Assert.False(CalendarioAcordateSync.Pendiente(guardado));
    }

    [Fact]
    public async Task Mandar_GeneralSinEnviar_NoManda()
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.General, "Ideas", _tiempo.GetLocalNow().DateTime);
        r.Fecha = new DateOnly(2026, 12, 10);
        await _recordatorios.CrearAsync(r);
        await Sync();
        Assert.Equal(0, _cliente.Escrituras);
    }

    [Fact]
    public async Task Finalizar_ReemplazaConTilde()
    {
        var r = await Importante();
        await Sync();
        Despues();
        await _recordatorios.MoverAsync(r.Id, EstadoTablero.Finalizado, 0);
        await Sync();
        Assert.Equal("✓ Banco", _cliente.Escritos[CalId][R(r.Id).GoogleEventId!].Titulo);
    }

    [Fact]
    public async Task Archivar_NoTocaElEvento()
    {
        var r = await Importante();
        await Sync();
        Despues();
        await _recordatorios.MoverAsync(r.Id, EstadoTablero.Finalizado, 0);
        await Sync();
        var escrituras = _cliente.Escrituras;

        _tiempo.Advance(TimeSpan.FromDays(8));
        Assert.Equal(1, await _recordatorios.ArchivarVencidosAsync());
        await Sync();

        Assert.Equal(escrituras, _cliente.Escrituras);
    }

    [Fact]
    public async Task Restaurar_EventoBorradoEnGoogle_LoVuelveACrear()
    {
        var r = await Importante();
        await Sync();
        var viejo = R(r.Id).GoogleEventId!;
        Despues();
        await _recordatorios.MoverAsync(r.Id, EstadoTablero.Finalizado, 0);
        await Sync();
        _tiempo.Advance(TimeSpan.FromDays(8));
        await _recordatorios.ArchivarVencidosAsync();
        _cliente.Escritos[CalId].Remove(viejo);

        Despues();
        await _recordatorios.RestaurarAsync(r.Id);
        await Sync();

        // El id sale del recordatorio (sincronización con Drive): vuelve el mismo evento, no uno nuevo.
        var nuevo = R(r.Id).GoogleEventId!;
        Assert.Equal(viejo, nuevo);
        Assert.Equal("Banco", _cliente.Escritos[CalId][nuevo].Titulo);
    }

    [Fact]
    public async Task DesactivarEnviar_BorraElEvento()
    {
        var r = await Importante();
        await Sync();
        var id = R(r.Id).GoogleEventId!;
        Despues();
        var editado = R(r.Id);
        editado.EnviarAGoogle = false;
        await _recordatorios.GuardarAsync(editado);

        await Sync();

        Assert.Contains(id, _cliente.Borrados);
        Assert.Null(R(r.Id).GoogleEventId);
    }

    [Fact]
    public async Task BorrarDefinitivo_BorraElEventoEnLaProxima()
    {
        var r = await Importante();
        await Sync();
        var id = R(r.Id).GoogleEventId!;
        await _recordatorios.BorrarDefinitivoAsync(r.Id);

        await Sync();

        Assert.Contains(id, _cliente.Borrados);
        Assert.Empty(_cfg.Actual.EventosGoogleABorrar);
    }

    [Fact]
    public async Task Mandar_SeCortaLaRed_LoYaMandadoNoSeRepite()
    {
        var a = await Importante("Banco");
        var b = await Importante("Dentista");
        _cliente.ErrorEscritura = new ErrorGoogle(null, "sin red");
        _cliente.EscriturasAntesDelError = 1;

        await Assert.ThrowsAsync<ErrorGoogle>(Sync);
        Assert.Equal(1, new[] { a, b }.Count(x => R(x.Id).GoogleEventId is not null));

        await Sync();
        Assert.Equal(2, _cliente.Escrituras);
        Assert.All(new[] { a, b }, x => Assert.NotNull(R(x.Id).GoogleEventId));
    }

    [Fact]
    public async Task Traer_CambioEnGoogleMasNuevo_SeReflejaEnElRecordatorio()
    {
        var r = await Importante();
        await Sync();
        var id = R(r.Id).GoogleEventId!;
        Despues(60);
        _cliente.CambiosPendientes.Enqueue(([new EventoRemoto(id, "x", false, "Banco tarde", new DateOnly(2026, 12, 12), new TimeOnly(18, 0),
            false, false, _tiempo.GetLocalNow().DateTime, r.Id)], "s9"));
        var escrituras = _cliente.Escrituras;

        await Sync();

        var g = R(r.Id);
        Assert.Equal(("Banco tarde", (DateOnly?)new DateOnly(2026, 12, 12), (TimeOnly?)new TimeOnly(18, 0)), (g.Titulo, g.Fecha, g.Hora));
        Assert.Equal("s9", _cfg.Actual.SyncTokenAcordate);
        Assert.Equal(escrituras, _cliente.Escrituras);
    }

    [Fact]
    public async Task Traer_EcoDeLoMandado_NoCambiaNada()
    {
        var r = await Importante();
        await Sync();
        var enviado = R(r.Id);
        Despues();
        enviado.Titulo = "Banco local";
        await _recordatorios.GuardarAsync(enviado);
        Despues();
        // Vuelve lo que mandó Acordate (mismo etag), con un "updated" posterior a la edición local.
        _cliente.CambiosPendientes.Enqueue(([new EventoRemoto(enviado.GoogleEventId!, enviado.GoogleEtag!, false, "Banco", enviado.Fecha, enviado.Hora,
            false, false, _tiempo.GetLocalNow().DateTime, r.Id)], "s9"));

        await Sync();

        Assert.Equal("Banco local", R(r.Id).Titulo);
        Assert.Equal("Banco local", _cliente.Escritos[CalId][enviado.GoogleEventId!].Titulo);
    }

    [Fact]
    public async Task Traer_BorradoEnGoogle_Archiva()
    {
        var r = await Importante();
        await Sync();
        var id = R(r.Id).GoogleEventId!;
        _cliente.CambiosPendientes.Enqueue(([new EventoRemoto(id, "", true, "", null, null, false, false, default, null)], "s9"));
        var escrituras = _cliente.Escrituras;

        await Sync();

        Assert.True(R(r.Id).Archivado);
        Assert.Equal(escrituras, _cliente.Escrituras);
    }

    [Fact]
    public async Task Traer_SyncTokenVencido_LeeTodoDeNuevo()
    {
        await Importante();
        await Sync();
        var token = _cfg.Actual.SyncTokenAcordate;
        _cliente.ErrorCambios = new ErrorGoogle(410, "Gone");

        await Sync();

        Assert.Equal([token, null], _cliente.TokensPedidos.TakeLast(2));
        Assert.Single(await _repo.ObtenerTodosAsync());
        Assert.NotNull(_cfg.Actual.SyncTokenAcordate);
    }

    [Fact]
    public async Task CalendarioBorradoEnGoogle_LoRecreaYReenvia()
    {
        var r = await Importante();
        await Sync();
        var viejo = CalId;
        _cliente.ErrorCambios = new ErrorGoogle(404, "Not Found");

        await Sync();

        Assert.Equal(2, _cliente.CalendariosCreados);
        Assert.NotEqual(viejo, CalId);
        Assert.Equal("Banco", _cliente.Escritos[CalId][R(r.Id).GoogleEventId!].Titulo);
    }

    // ---- Revisión final ----

    [Fact]
    public async Task DesactivarEnviar_ElEcoDelBorrado_NoArchiva()
    {
        var r = await Importante();
        await Sync();
        var id = R(r.Id).GoogleEventId!;
        Despues();
        var editado = R(r.Id);
        editado.EnviarAGoogle = false;
        await _recordatorios.GuardarAsync(editado);
        await Sync();
        // Google devuelve el borrado que hizo Acordate, con el acordateId.
        _cliente.CambiosPendientes.Enqueue(([new EventoRemoto(id, "e9", true, "Banco", null, null, false, false, _tiempo.GetLocalNow().DateTime, r.Id)], "s9"));

        await Sync();

        Assert.False(R(r.Id).Archivado);
    }

    [Fact]
    public async Task EdicionDuranteElEnvio_NoSePierde()
    {
        var r = await Importante();
        _cliente.AlEscribir = () =>
        {
            _cliente.AlEscribir = null;
            Despues();
            var e = R(r.Id);
            e.Titulo = "Banco editado";
            _recordatorios.GuardarAsync(e).GetAwaiter().GetResult();
        };

        await Sync();
        Assert.Equal("Banco editado", R(r.Id).Titulo);
        Assert.True(CalendarioAcordateSync.Pendiente(R(r.Id)));

        await Sync();
        Assert.Equal("Banco editado", _cliente.Escritos[CalId][R(r.Id).GoogleEventId!].Titulo);
    }

    [Fact]
    public async Task BorrarDuranteElEnvio_BorraElEventoCreado()
    {
        var r = await Importante();
        _cliente.AlEscribir = () =>
        {
            _cliente.AlEscribir = null;
            _recordatorios.BorrarDefinitivoAsync(r.Id).GetAwaiter().GetResult();
        };

        await Sync();
        Assert.Empty(await _repo.ObtenerTodosAsync());

        await Sync();
        Assert.Empty(_cliente.Escritos[CalId]);
    }

    [Fact]
    public async Task RespuestaPerdida_AlTraerLoEnlazaSinDuplicar()
    {
        var r = await Importante();
        await Sync();
        var g = R(r.Id);
        var id = g.GoogleEventId!;
        // Google lo creó, pero la respuesta no llegó: el recordatorio quedó sin id.
        g.GoogleEventId = null;
        g.GoogleEtag = null;
        await _repo.GuardarAsync(g);
        _cliente.CambiosPendientes.Enqueue(([new EventoRemoto(id, "e1", false, "Banco", g.Fecha, g.Hora, false, false, _tiempo.GetLocalNow().DateTime, r.Id)], "s9"));

        await Sync();

        Assert.Single(_cliente.Escritos[CalId]);
        Assert.Equal(id, R(r.Id).GoogleEventId);
    }

    [Fact]
    public async Task ReconectarConOtraCuenta_VuelveAMandarTodo()
    {
        var r = await Importante();
        await Sync();
        // Desconectar olvida el calendario y el token; la otra cuenta no tiene ningún «Acordate».
        await _cfg.ActualizarAsync(c => c with { CalendarioAcordateId = null, SyncTokenAcordate = null });

        await Sync();

        Assert.Equal(2, _cliente.CalendariosCreados);
        Assert.Equal("Banco", _cliente.Escritos[CalId][R(r.Id).GoogleEventId!].Titulo);
    }

    // ---- Sincronización con Drive, tarea 5 ----

    [Fact]
    public async Task Crear_UsaIdDerivadoDelRecordatorio()
    {
        var r = await Importante();
        await Sync();

        Assert.Equal(MapeoRecordatorio.IdEventoGoogle(r.Id), R(r.Id).GoogleEventId);
    }

    [Fact]
    public async Task Crear_409_ReemplazaYConfirma()
    {
        await Sync();
        var r = await Importante("Banco nuevo");
        // Otro dispositivo ya lo creó en Google antes de que se juntaran las copias.
        _cliente.Escritos[CalId][MapeoRecordatorio.IdEventoGoogle(r.Id)] = new EventoGoogleDeseado(r.Id, "Banco viejo", null, new DateOnly(2026, 12, 10), null, null);
        Despues();

        await Sync();

        Assert.Equal(MapeoRecordatorio.IdEventoGoogle(r.Id), R(r.Id).GoogleEventId);
        Assert.Equal("Banco nuevo", _cliente.Escritos[CalId][MapeoRecordatorio.IdEventoGoogle(r.Id)].Titulo);
    }

    [Fact]
    public async Task Restaurado_TrasBorradoEnGoogle_VuelveAQuedarConfirmado()
    {
        var r = await Importante();
        await Sync();
        var copia = R(r.Id);
        Despues();
        await _recordatorios.BorrarDefinitivoAsync(r.Id);
        await Sync();
        Assert.Contains(MapeoRecordatorio.IdEventoGoogle(r.Id), _cliente.Cancelados);

        Despues();
        await _recordatorios.RestaurarAsync(copia);
        await Sync();

        Assert.True(_cliente.Escritos[CalId].ContainsKey(MapeoRecordatorio.IdEventoGoogle(r.Id)));
        Assert.DoesNotContain(MapeoRecordatorio.IdEventoGoogle(r.Id), _cliente.Cancelados);
        Assert.Equal(MapeoRecordatorio.IdEventoGoogle(r.Id), R(r.Id).GoogleEventId);
    }

    // ---- Revisión final de Drive: lo editado en Google cuenta como cambio para Drive ----

    [Fact]
    public async Task Traer_CambioEnGoogle_MarcaModificadoEn()
    {
        var r = await Importante();
        await Sync();
        var id = R(r.Id).GoogleEventId!;
        var antes = R(r.Id).ModificadoEn;
        Despues(60);
        _cliente.CambiosPendientes.Enqueue(([new EventoRemoto(id, "x", false, "Banco tarde", new DateOnly(2026, 12, 12), new TimeOnly(18, 0),
            false, false, _tiempo.GetLocalNow().DateTime, r.Id)], "s9"));

        await Sync();

        Assert.Equal("Banco tarde", R(r.Id).Titulo);
        Assert.True(R(r.Id).ModificadoEn > antes);
    }
}
