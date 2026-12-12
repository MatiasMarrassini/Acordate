using Acordate.Components.Notas;
using Acordate.Models;
using Acordate.Services;
using Acordate.Services.Google;
using Acordate.Storage;
using Acordate.Tests.Fakes;
using Acordate.Tests.Services;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using MudBlazor;

namespace Acordate.Tests.Components;

/// <summary>Tanda B: líneas de una nota que se convierten en recordatorios.</summary>
public class NotasSugerenciasTests : MudBunitContext
{
    private readonly RepositorioEnMemoria<Nota> _notas = new();
    private readonly RepositorioEnMemoria<Recordatorio> _recordatorios = new();
    private readonly FakeTimeProvider _tiempo = new(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));   // miércoles
    private readonly IRenderedComponent<MudDialogProvider> _dialogos;

    public NotasSugerenciasTests()
    {
        _tiempo.SetLocalTimeZone(TimeZoneInfo.Utc);
        var cfg = new ConfiguracionService(new AlmacenConfiguracionEnMemoria());
        cfg.InicializarAsync().GetAwaiter().GetResult();
        Services.AddSingleton<TimeProvider>(_tiempo);
        Services.AddSingleton(cfg);
        Services.AddSingleton(new NotasService(_notas, _tiempo));
        Services.AddSingleton(new RecordatoriosService(_recordatorios, cfg, _tiempo));
        Services.AddSingleton(new GoogleCalendarService(new ClienteGoogleFalso(_tiempo, configurado: false), new RepositorioEnMemoria<EventoExterno>(), cfg, _tiempo));
        Render<MudPopoverProvider>();
        _dialogos = Render<MudDialogProvider>();
    }

    private void Abrir(string cuerpo)
    {
        var n = new Nota { Id = Guid.NewGuid(), Titulo = "Semana", Cuerpo = cuerpo, CreadoEn = _tiempo.GetLocalNow().DateTime, ActualizadoEn = _tiempo.GetLocalNow().DateTime };
        _notas.GuardarAsync(n).GetAwaiter().GetResult();
        _ = _dialogos.InvokeAsync(() => AbrirNota.EditarAsync(Services.GetRequiredService<IDialogService>(), n.Id));
        _dialogos.WaitForElement("[data-test=cuerpo-nota]");
    }

    private IReadOnlyList<Recordatorio> Recordatorios() => _recordatorios.ObtenerTodosAsync().GetAwaiter().GetResult();

    [Fact]
    public void Editor_MuestraSugerencias()
    {
        Abrir("Cosas\nviernes 18 turno médico\na las 9 llamar");

        var chip = _dialogos.WaitForElement("[data-test=sugerencia-1]");
        Assert.Contains("Turno médico", chip.TextContent);
        Assert.Single(_dialogos.FindAll("[data-test^=sugerencia-]"));
    }

    [Fact]
    public void Sugerencia_CrearRecordatorio_Desaparece()
    {
        Abrir("viernes 18 turno médico");

        _dialogos.WaitForElement("[data-test=sugerencia-0]").Click();
        _dialogos.WaitForAssertion(() => Assert.Equal("Turno médico", _dialogos.Find("input[data-test=titulo]").GetAttribute("value")));
        _dialogos.Find("[data-test=guardar]").Click();

        _dialogos.WaitForAssertion(() => Assert.Empty(_dialogos.FindAll("[data-test^=sugerencia-]")));
        var r = Assert.Single(Recordatorios());
        Assert.Equal((new DateOnly(2026, 12, 11), new TimeOnly(18, 0)), (r.Fecha!.Value, r.Hora!.Value));
        Assert.NotNull(_dialogos.Find("[data-test=cuerpo-nota]"));   // la nota sigue abierta
    }

    [Fact]
    public void Sugerencias_SeActualizanAlEscribir()
    {
        Abrir("comprar pan");
        Assert.Empty(_dialogos.FindAll("[data-test^=sugerencia-]"));

        var editor = _dialogos.FindComponent<EditorNota>();
        editor.InvokeAsync(() => editor.Instance.AlCambiar(DocumentoNota.DesdeTextoPlano("comprar pan\nmañana dentista"), "comprar pan\nmañana dentista\n"));

        _dialogos.WaitForAssertion(() => Assert.Contains("Dentista", _dialogos.Find("[data-test=sugerencia-1]").TextContent));
    }

    [Fact]
    public void AlCrearRecordatorio_AbreElDialogoConLaLinea()
    {
        Abrir("Cosas");
        var editor = _dialogos.FindComponent<EditorNota>();

        _ = editor.InvokeAsync(() => editor.Instance.AlCrearRecordatorio("llamar a Ana urgente"));

        _dialogos.WaitForAssertion(() => Assert.Equal("Llamar a Ana", _dialogos.Find("input[data-test=titulo]").GetAttribute("value")));
        Assert.Contains("elegida", _dialogos.Find("[data-test=importancia-Urgente]").ClassName);
    }
}
