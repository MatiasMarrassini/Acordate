using Acordate.Models;
using Acordate.Services;
using Acordate.Storage;
using Microsoft.Extensions.Time.Testing;

namespace Acordate.Tests.Services;

public class NotasServiceTests
{
    private readonly RepositorioEnMemoria<Nota> _repo = new();
    private readonly FakeTimeProvider _tiempo = new(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));
    private readonly NotasService _svc;
    private int _avisos;

    public NotasServiceTests()
    {
        _tiempo.SetLocalTimeZone(TimeZoneInfo.Utc);
        _svc = new NotasService(_repo, _tiempo);
        _svc.Cambio += () => _avisos++;
    }

    private async Task<Nota> Guardada(string titulo, DateTime actualizada, bool fijada = false)
    {
        var n = new Nota { Id = Guid.NewGuid(), Titulo = titulo, Fijada = fijada, CreadoEn = actualizada, ActualizadoEn = actualizada };
        await _repo.GuardarAsync(n);
        return n;
    }

    [Fact]
    public async Task Nueva_NoSeGuardaHastaTenerTexto()
    {
        var n = _svc.Nueva();
        Assert.NotEqual(Guid.Empty, n.Id);
        Assert.Equal(new DateTime(2026, 12, 9, 10, 0, 0), n.CreadoEn);
        Assert.Empty(await _repo.ObtenerTodosAsync());
    }

    [Fact]
    public async Task Guardar_ConTexto_GuardaYActualizaFecha()
    {
        var n = _svc.Nueva();
        n.Titulo = "Películas";
        _tiempo.Advance(TimeSpan.FromMinutes(5));

        await _svc.GuardarAsync(n);

        var guardada = Assert.Single(await _repo.ObtenerTodosAsync());
        Assert.Equal(new DateTime(2026, 12, 9, 10, 5, 0), guardada.ActualizadoEn);
        Assert.Equal(1, _avisos);
    }

    [Fact]
    public async Task Guardar_VaciaNueva_NoGuardaNiAvisa()
    {
        await _svc.GuardarAsync(_svc.Nueva());
        Assert.Empty(await _repo.ObtenerTodosAsync());
        Assert.Equal(0, _avisos);
    }

    [Fact]
    public async Task Guardar_VaciaExistente_LaBorra()
    {
        var n = await Guardada("Ideas", new DateTime(2026, 12, 1));
        var copia = new Nota { Id = n.Id, Titulo = "  ", Cuerpo = " \n ", CreadoEn = n.CreadoEn };

        await _svc.GuardarAsync(copia);

        Assert.Empty(await _repo.ObtenerTodosAsync());
        Assert.Equal(1, _avisos);
    }

    [Fact]
    public async Task Fijar_NoCambiaActualizadoEn()
    {
        var n = await Guardada("Ideas", new DateTime(2026, 12, 1));
        await _svc.FijarAsync(n.Id, true);
        var g = await _repo.ObtenerAsync(n.Id);
        Assert.True(g!.Fijada);
        Assert.Equal(new DateTime(2026, 12, 1), g.ActualizadoEn);
        Assert.Equal(1, _avisos);
    }

    [Fact]
    public async Task CambiarColor_Desconocido_QuedaSinColor()
    {
        var n = await Guardada("Ideas", new DateTime(2026, 12, 1));
        await _svc.CambiarColorAsync(n.Id, "verde");
        Assert.Equal("verde", (await _repo.ObtenerAsync(n.Id))!.Color);
        await _svc.CambiarColorAsync(n.Id, "fucsia");
        Assert.Null((await _repo.ObtenerAsync(n.Id))!.Color);
    }

    [Fact]
    public async Task ObtenerTodas_FijadasPrimeroLuegoMasRecientes()
    {
        await Guardada("A", new DateTime(2026, 11, 1), fijada: true);
        await Guardada("B", new DateTime(2026, 12, 1));
        await Guardada("C", new DateTime(2026, 12, 5));
        Assert.Equal(["A", "C", "B"], (await _svc.ObtenerTodasAsync()).Select(n => n.Titulo));
    }

    [Fact]
    public async Task TildarDesdeTarjeta_GuardaYReordenaNada()
    {
        var antes = new DateTime(2026, 12, 1, 9, 0, 0);
        var n = await Guardada("Compras", antes);
        n.Formato = """{"ops":[{"insert":"Leche"},{"insert":"\n","attributes":{"list":"unchecked"}}]}""";
        n.Cuerpo = "Leche";
        await _repo.GuardarAsync(n);
        _avisos = 0;

        await _svc.AlternarTildeAsync(n.Id, 0);

        var guardada = (await _repo.ObtenerAsync(n.Id))!;
        Assert.True(DocumentoNota.Leer(guardada)[0].Tildada);
        Assert.Equal(antes, guardada.ActualizadoEn);   // tildar no la sube en la grilla
        Assert.Equal("Leche", guardada.Cuerpo);
        Assert.Equal(1, _avisos);
    }

    [Fact]
    public async Task Tildar_NotaVieja_NoHaceNada()
    {
        var n = await Guardada("Vieja", new DateTime(2026, 12, 1));
        n.Cuerpo = "- Pan";
        await _repo.GuardarAsync(n);

        await _svc.AlternarTildeAsync(n.Id, 0);

        Assert.Null((await _repo.ObtenerAsync(n.Id))!.Formato);
    }

    // ---- Revisión de la tanda E4: una nota con solo una imagen ----

    [Fact]
    public async Task SoloImagen_SeGuarda()
    {
        var n = _svc.Nueva();
        n.Formato = """{"ops":[{"insert":{"image":"data:image/jpeg;base64,AAAA"}},{"insert":"\n"}]}""";

        await _svc.GuardarAsync(n);

        Assert.NotNull(await _repo.ObtenerAsync(n.Id));
    }
}
