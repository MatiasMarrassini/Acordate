using Acordate.Components.Notas;
using Acordate.Components.Recordatorios;
using Acordate.Models;
using Acordate.Services;
using Acordate.Storage;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Acordate.Tests.Components;

public class ChipsEtiquetasTests : MudBunitContext
{
    private static readonly DateTime Ahora = new(2026, 12, 9, 10, 0, 0);
    private readonly EtiquetasService _svc;

    public ChipsEtiquetasTests()
    {
        var cfg = new ConfiguracionService(new AlmacenConfiguracionEnMemoria());
        cfg.InicializarAsync().GetAwaiter().GetResult();
        var tiempo = new FakeTimeProvider(new DateTimeOffset(Ahora, TimeSpan.Zero));
        Services.AddSingleton<TimeProvider>(tiempo);
        Services.AddSingleton(cfg);
        Services.AddSingleton(new RecordatoriosService(new RepositorioEnMemoria<Recordatorio>(), cfg, tiempo));
        Services.AddSingleton(new NotasService(new RepositorioEnMemoria<Nota>(), tiempo));
        _svc = Services.GetRequiredService<EtiquetasService>();
    }

    private Guid Tag(string nombre) => _svc.ObtenerOCrearAsync(nombre).GetAwaiter().GetResult()!.Id;

    private static Recordatorio Con(params Guid[] etiquetas)
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.General, "Examen", Ahora);
        r.Etiquetas = [.. etiquetas];
        return r;
    }

    [Fact]
    public void Card_MuestraHastaTresChips()
    {
        var r = Con(Tag("A"), Tag("B"), Tag("C"), Tag("D"), Tag("E"));

        var cut = Render<CardRecordatorio>(p => p.Add(x => x.Recordatorio, r));

        Assert.Equal(3, cut.FindAll(".chip-etiqueta").Count);
        Assert.Equal("+2", cut.Find("[data-test=mas-etiquetas]").TextContent.Trim());
    }

    [Fact]
    public void Card_IgnoraIdsQueNoExisten()
    {
        var r = Con(Tag("Facultad"), Guid.NewGuid());

        var cut = Render<CardRecordatorio>(p => p.Add(x => x.Recordatorio, r));

        Assert.Single(cut.FindAll(".chip-etiqueta"));
        Assert.Empty(cut.FindAll("[data-test=mas-etiquetas]"));
    }

    [Fact]
    public void Card_SinEtiquetas_NoMuestraNada()
    {
        var cut = Render<CardRecordatorio>(p => p.Add(x => x.Recordatorio, Con(Guid.NewGuid())));

        Assert.Empty(cut.FindAll(".etiquetas"));
    }

    [Fact]
    public void Chip_EnCard_NoAbreLaCard()
    {
        var id = Tag("Facultad");
        var abiertas = 0;
        var cut = Render<CardRecordatorio>(p => p.Add(x => x.Recordatorio, Con(id)).Add(x => x.AlClick, () => abiertas++));

        cut.Find("[data-test=chip-Facultad] button.nombre").Click();

        Assert.Equal(0, abiertas);
        Assert.EndsWith($"etiquetas?id={id}", Services.GetRequiredService<NavigationManager>().Uri);
    }

    [Fact]
    public void Tarjeta_MuestraChips()
    {
        var id = Tag("Facultad");
        var n = new Nota { Id = Guid.NewGuid(), Titulo = "Cap 3", Etiquetas = [id] };
        var abiertas = 0;

        var cut = Render<TarjetaNota>(p => p.Add(x => x.Nota, n).Add(x => x.AlAbrir, () => abiertas++));
        cut.Find("[data-test=chip-Facultad] button.nombre").Click();

        Assert.Equal(0, abiertas);
        Assert.EndsWith($"etiquetas?id={id}", Services.GetRequiredService<NavigationManager>().Uri);
    }
}
