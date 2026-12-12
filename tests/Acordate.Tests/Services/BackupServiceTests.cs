using Acordate.Models;
using Acordate.Services;
using Acordate.Storage;
using Microsoft.Extensions.Time.Testing;

namespace Acordate.Tests.Services;

public class BackupServiceTests
{
    private readonly RepositorioEnMemoria<Recordatorio> _recordatorios = new();
    private readonly RepositorioEnMemoria<Nota> _notas = new();
    private readonly ConfiguracionService _cfg = new(new AlmacenConfiguracionEnMemoria());
    private readonly BackupService _backup;

    public BackupServiceTests()
    {
        _cfg.InicializarAsync().GetAwaiter().GetResult();
        _backup = new BackupService(_recordatorios, _notas, _cfg,
            new FakeTimeProvider(new DateTimeOffset(2026, 12, 9, 15, 0, 0, TimeSpan.Zero)));
    }

    [Fact]
    public async Task ExportarEImportar_IdaYVuelta_ConservaTodo()
    {
        var ahora = new DateTime(2026, 12, 9, 10, 0, 0);
        var importante = RecordatorioFactory.Crear(TipoRecordatorio.Importante, "Comida perro", ahora);
        importante.Historial.Add(new Avance { Fecha = ahora, Texto = "Se realizó la compra" });
        var rutina = RecordatorioFactory.Crear(TipoRecordatorio.Rutina, "Sacar la basura", ahora);
        rutina.DiasCompletados.Add(new DateOnly(2026, 12, 8));
        var nota = new Nota { Id = Guid.NewGuid(), Titulo = "Películas", Cuerpo = "- Uncharted" };
        await _recordatorios.GuardarAsync(importante);
        await _recordatorios.GuardarAsync(rutina);
        await _notas.GuardarAsync(nota);
        await _cfg.ActualizarAsync(c => c with { NombreUsuario = "Matías" });

        var json = await _backup.ExportarAsync();
        await _recordatorios.ReemplazarTodosAsync([]);
        await _notas.ReemplazarTodosAsync([]);
        await _cfg.ReemplazarAsync(new Configuracion());
        var resultado = await _backup.ImportarAsync(json);

        Assert.True(resultado.Exito);
        Assert.Equal(2, resultado.Recordatorios);
        Assert.Equal(1, resultado.Notas);
        var imp = await _recordatorios.ObtenerAsync(importante.Id);
        Assert.Equal("Se realizó la compra", imp!.Historial[0].Texto);
        var rut = await _recordatorios.ObtenerAsync(rutina.Id);
        Assert.Contains(new DateOnly(2026, 12, 8), rut!.DiasCompletados);
        Assert.Equal("Películas", (await _notas.ObtenerAsync(nota.Id))!.Titulo);
        Assert.Equal("Matías", _cfg.Actual.NombreUsuario);
    }

    [Theory]
    [InlineData("esto no es json")]
    [InlineData("{\"version\": 99, \"recordatorios\": [], \"notas\": []}")]
    [InlineData("")]
    public async Task Importar_Invalido_DevuelveErrorYNoTocaLosDatos(string json)
    {
        var existente = RecordatorioFactory.Crear(TipoRecordatorio.General, "No me borres", DateTime.Now);
        await _recordatorios.GuardarAsync(existente);
        await _cfg.ActualizarAsync(c => c with { NombreUsuario = "Matías" });

        var resultado = await _backup.ImportarAsync(json);

        Assert.False(resultado.Exito);
        Assert.False(string.IsNullOrWhiteSpace(resultado.Error));
        Assert.Single(await _recordatorios.ObtenerTodosAsync());
        Assert.Equal("Matías", _cfg.Actual.NombreUsuario);
    }

    [Fact]
    public async Task Importar_SinConfiguracionNiCamposOpcionales_UsaValoresPorDefecto()
    {
        var id = Guid.NewGuid();
        var json = $$"""
            {"version":1,"exportadoEn":"2026-12-09T00:00:00","recordatorios":[{"id":"{{id}}","titulo":"x","historial":null,"diasCompletados":null}],"notas":null}
            """;

        var resultado = await _backup.ImportarAsync(json);

        Assert.True(resultado.Exito);
        Assert.Equal(7, _cfg.Actual.DiasHastaArchivar);
        var r = await _recordatorios.ObtenerAsync(id);
        Assert.NotNull(r!.Historial);
        Assert.Empty(r.Historial);
        Assert.NotNull(r.DiasCompletados);
        Assert.Empty(await _notas.ObtenerTodosAsync());
    }

    [Fact]
    public async Task Importar_EntradasSinIdOConIdRepetido_NoSePierdenYElConteoEsReal()
    {
        var repetido = Guid.NewGuid();
        var json = $$"""
            {"version":1,"exportadoEn":"2026-12-09T00:00:00",
             "recordatorios":[{"titulo":"a"},{"titulo":"b"},{"id":"{{repetido}}","titulo":"c"},{"id":"{{repetido}}","titulo":"d"}],
             "notas":[{"titulo":"n1"},{"titulo":"n2"}]}
            """;

        var resultado = await _backup.ImportarAsync(json);

        Assert.True(resultado.Exito);
        var guardados = await _recordatorios.ObtenerTodosAsync();
        Assert.Equal(4, guardados.Count);
        Assert.Equal(4, resultado.Recordatorios);
        Assert.DoesNotContain(guardados, r => r.Id == Guid.Empty);
        Assert.Equal(2, (await _notas.ObtenerTodosAsync()).Count);
        Assert.Equal(2, resultado.Notas);
    }

    [Theory]
    [InlineData("esto no es json")]
    [InlineData("{\"version\": 99}")]
    public void Preparar_Invalido_DevuelveErrorSinBackup(string json)
    {
        var preparado = _backup.Preparar(json);

        Assert.Null(preparado.Backup);
        Assert.False(string.IsNullOrWhiteSpace(preparado.Error));
    }

    [Fact]
    public async Task Exportar_IncluyeVersionActual()
    {
        var json = await _backup.ExportarAsync();

        Assert.Contains("\"version\": 1", json);
    }

    [Fact]
    public async Task Importar_OlvidaLaSincronizacionConGoogle()
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Importante, "Banco", DateTime.Now);
        r.GoogleEventId = "ev1";
        r.GoogleEtag = "e1";
        r.UltimaSync = DateTime.Now;
        await _recordatorios.GuardarAsync(r);
        await _cfg.ActualizarAsync(c => c with { CalendarioAcordateId = "cal", SyncTokenAcordate = "s1", EventosGoogleABorrar = ["ev0"] });
        var json = await _backup.ExportarAsync();

        await _backup.ImportarAsync(json);

        var importado = Assert.Single(await _recordatorios.ObtenerTodosAsync());
        Assert.Equal(((string?)null, (string?)null, (DateTime?)null), (importado.GoogleEventId, importado.GoogleEtag, importado.UltimaSync));
        Assert.Equal(((string?)null, (string?)null), (_cfg.Actual.CalendarioAcordateId, _cfg.Actual.SyncTokenAcordate));
        Assert.Empty(_cfg.Actual.EventosGoogleABorrar);
    }

    // Un backup editado a mano con una checklist rota no tiene que romper las pantallas (tanda D).
    [Theory]
    [InlineData("null")]
    [InlineData("[null,{\"texto\":null},{\"id\":\"11111111-1111-1111-1111-111111111111\",\"texto\":\"a\"},{\"id\":\"11111111-1111-1111-1111-111111111111\",\"texto\":\"b\"}]")]
    public async Task Importar_ChecklistRota_SeNormaliza(string checklist)
    {
        var id = Guid.NewGuid();
        var json = $$"""
            {"version":1,"exportadoEn":"2026-12-09T00:00:00","recordatorios":[{"id":"{{id}}","titulo":"x","checklist":{{checklist}}}]}
            """;

        Assert.True((await _backup.ImportarAsync(json)).Exito);

        var r = (await _recordatorios.ObtenerAsync(id))!;
        Assert.NotNull(r.Checklist);
        Assert.All(r.Checklist, i => Assert.NotNull(i.Texto));
        Assert.Equal(r.Checklist.Count, r.Checklist.Select(i => i.Id).Distinct().Count());
    }
}
