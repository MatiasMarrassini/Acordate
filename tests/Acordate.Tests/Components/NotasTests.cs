using Acordate.Components.Notas;
using Acordate.Models;
using Acordate.Services;
using Acordate.Storage;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using MudBlazor;

namespace Acordate.Tests.Components;

public class NotasTests : MudBunitContext
{
    private readonly RepositorioEnMemoria<Nota> _repo = new();
    private readonly FakeTimeProvider _tiempo = new(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));
    private readonly NotasService _svc;
    private readonly IRenderedComponent<MudDialogProvider> _dialogos;

    public NotasTests()
    {
        _svc = new NotasService(_repo, _tiempo);
        Services.AddSingleton<TimeProvider>(_tiempo);
        Services.AddSingleton(_svc);
        Render<MudPopoverProvider>();
        _dialogos = Render<MudDialogProvider>();
    }

    private Nota Guardar(string titulo, string cuerpo = "", bool fijada = false, string? color = null, int diasAtras = 1)
    {
        var fecha = new DateTime(2026, 12, 9, 10, 0, 0).AddDays(-diasAtras);
        var n = new Nota { Id = Guid.NewGuid(), Titulo = titulo, Cuerpo = cuerpo, Fijada = fijada, Color = color, CreadoEn = fecha, ActualizadoEn = fecha };
        _repo.GuardarAsync(n).GetAwaiter().GetResult();
        return n;
    }

    // ---- TarjetaNota ----

    [Fact]
    public void Tarjeta_MuestraViñetasYTitulo()
    {
        var n = Guardar("Películas", "- Uncharted\n- La La Land");
        var cut = Render<TarjetaNota>(p => p.Add(x => x.Nota, n));
        Assert.Equal(2, cut.FindAll(".vineta").Count);
        Assert.Equal("Películas", cut.Find(".nota-titulo").TextContent.Trim());
    }

    [Fact]
    public void Tarjeta_ColorConocido_AplicaClase_DesconocidoNo()
    {
        var verde = Render<TarjetaNota>(p => p.Add(x => x.Nota, Guardar("A", color: "verde")));
        Assert.Contains("color-verde", verde.Find("article").ClassList);
        var raro = Render<TarjetaNota>(p => p.Add(x => x.Nota, Guardar("B", color: "fucsia")));
        Assert.DoesNotContain(raro.Find("article").ClassList, c => c.StartsWith("color-"));
    }

    [Fact]
    public void Tarjeta_Fijar_NoAbre()
    {
        var n = Guardar("A");
        int abrir = 0, fijar = 0;
        var cut = Render<TarjetaNota>(p => p.Add(x => x.Nota, n)
            .Add(x => x.AlAbrir, () => abrir++)
            .Add(x => x.AlFijar, () => fijar++));
        cut.Find($"[data-test=fijar-{n.Id}]").Click();
        Assert.Equal((0, 1), (abrir, fijar));
    }
}
