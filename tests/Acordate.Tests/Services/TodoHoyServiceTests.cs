using Acordate.Models;
using Acordate.Services;
using Acordate.Storage;
using Acordate.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace Acordate.Tests.Services;

public class TodoHoyServiceTests
{
    private readonly FakeTimeProvider _tiempo = new(new DateTimeOffset(2026, 12, 17, 10, 0, 0, TimeSpan.Zero));
    private readonly AlmacenTodoEnMemoria _almacen = new();
    private readonly RepositorioEnMemoria<Nota> _notasRepo = new();
    private readonly CanalTodoFalso _canal = new();

    private TodoHoyService Nuevo(ICanalTodo? canal = null) =>
        new(_almacen, canal ?? _canal, new NotasService(_notasRepo, _tiempo), _tiempo);

    private async Task<TodoHoyService> IniciadoAsync()
    {
        var s = Nuevo();
        await s.IniciarAsync();
        return s;
    }

    [Fact]
    public async Task Agregar_SeGuardaYOtroServicioLoVe()
    {
        var s = await IniciadoAsync();
        await s.AgregarAsync("Llamar", esTarea: true);

        var otro = Nuevo(new CanalTodoFalso());
        await otro.IniciarAsync();
        var r = Assert.Single(otro.Estado.Actual!.Renglones);
        Assert.Equal("Llamar", r.Texto);
        Assert.True(r.EsTarea);
    }

    [Fact]
    public async Task Agregar_SoloEspacios_NoAgrega()
    {
        var s = await IniciadoAsync();
        await s.AgregarAsync("   ", esTarea: true);
        Assert.Empty(s.Estado.Actual!.Renglones);
    }

    [Fact]
    public async Task Agregar_RecuerdaElTipo()
    {
        var s = await IniciadoAsync();
        await s.AgregarAsync("tel", esTarea: false);
        Assert.False(s.Estado.UltimoEsTarea);
    }

    [Fact]
    public async Task Editar_Vacio_BorraElRenglon()
    {
        var s = await IniciadoAsync();
        await s.AgregarAsync("Llamar", true);
        await s.EditarAsync(s.Estado.Actual!.Renglones[0].Id, "  ");
        Assert.Empty(s.Estado.Actual.Renglones);
    }

    [Fact]
    public async Task CambiarTipo_ATexto_DesmarcaHecho()
    {
        var s = await IniciadoAsync();
        await s.AgregarAsync("Llamar", true);
        var id = s.Estado.Actual!.Renglones[0].Id;
        await s.AlternarAsync(id);
        await s.CambiarTipoAsync(id);
        var r = s.Estado.Actual.Renglones[0];
        Assert.False(r.EsTarea);
        Assert.False(r.Hecho);
    }

    [Fact]
    public async Task Agregar_AvisaALasOtrasPestanas()
    {
        var s = await IniciadoAsync();
        var antes = _canal.Avisos;
        await s.AgregarAsync("Llamar", true);
        Assert.Equal(antes + 1, _canal.Avisos);
    }

    [Fact]
    public async Task CambioAfuera_Recarga()
    {
        var a = await IniciadoAsync();
        var cambios = 0;
        a.Cambio += () => cambios++;
        var b = Nuevo(new CanalTodoFalso());
        await b.IniciarAsync();
        await b.AgregarAsync("Desde la otra", true);

        await _canal.CambiarAfueraAsync();

        Assert.Equal("Desde la otra", Assert.Single(a.Estado.Actual!.Renglones).Texto);
        Assert.Equal(1, cambios);
    }

    [Fact]
    public async Task PasaMedianoche_RevisarDia_PasaAPendientes()
    {
        var s = await IniciadoAsync();
        await s.AgregarAsync("Llamar", true);
        _tiempo.Advance(TimeSpan.FromHours(15));

        await s.RevisarDiaAsync();

        Assert.Single(s.Estado.Pendientes);
        Assert.Empty(s.Estado.Actual!.Renglones);
        Assert.Equal(new DateOnly(2026, 12, 18), s.Estado.Actual.Fecha);
    }

    [Fact]
    public async Task MandarANotas_CreaNotaYVacia()
    {
        var s = await IniciadoAsync();
        await s.AgregarAsync("Llamar", true);
        await s.AgregarAsync("tel 1234", false);

        var id = await s.MandarANotasAsync();

        var nota = Assert.Single(await _notasRepo.ObtenerTodosAsync());
        Assert.Equal(id, nota.Id);
        Assert.Equal("To do 17/12/2026", nota.Titulo);
        Assert.Contains("unchecked", nota.Formato);
        Assert.Contains("tel 1234", nota.Cuerpo);
        Assert.Empty(s.Estado.Actual!.Renglones);
    }

    [Fact]
    public async Task MandarANotas_Vacio_NoCreaNada()
    {
        var s = await IniciadoAsync();
        Assert.Null(await s.MandarANotasAsync());
        Assert.Empty(await _notasRepo.ObtenerTodosAsync());
    }

    private async Task<TodoHoyService> ConDosDiasPendientesAsync()
    {
        var s = await IniciadoAsync();
        await s.AgregarAsync("Del 17", true);
        _tiempo.Advance(TimeSpan.FromDays(1));
        await s.RevisarDiaAsync();
        await s.AgregarAsync("Del 18", true);
        _tiempo.Advance(TimeSpan.FromDays(1));
        await s.RevisarDiaAsync();
        return s;
    }

    [Fact]
    public async Task MandarPendientes_UnaNotaPorDia()
    {
        var s = await ConDosDiasPendientesAsync();
        await s.MandarPendientesANotasAsync();

        var titulos = (await _notasRepo.ObtenerTodosAsync()).Select(n => n.Titulo).Order();
        Assert.Equal(["To do 17/12/2026", "To do 18/12/2026"], titulos);
        Assert.Empty(s.Estado.Pendientes);
    }

    [Fact]
    public async Task PasarPendientes_LasTraeAHoy()
    {
        var s = await ConDosDiasPendientesAsync();
        await s.PasarPendientesAHoyAsync();
        Assert.Equal(["Del 17", "Del 18"], s.Estado.Actual!.Renglones.Select(r => r.Texto));
    }

    [Fact]
    public async Task Descartar_YRestaurar_VuelveIgual()
    {
        var s = await ConDosDiasPendientesAsync();
        var descartados = await s.DescartarPendientesAsync();
        Assert.Empty(s.Estado.Pendientes);

        await s.RestaurarPendientesAsync(descartados);

        Assert.Equal(["Del 17", "Del 18"], s.Estado.Pendientes.SelectMany(d => d.Renglones).Select(r => r.Texto));
    }

    [Fact]
    public async Task BorrarTodo_DejaVacio()
    {
        var s = await ConDosDiasPendientesAsync();
        await s.AgregarAsync("hoy", true);
        await s.BorrarTodoAsync();

        Assert.Empty(s.Estado.Pendientes);
        Assert.Empty(s.Estado.Actual!.Renglones);
        Assert.Null(await _almacen.CargarAsync());
    }

    [Fact]
    public async Task AntesDeCargar_NoPisaLoGuardado()
    {
        var s = await IniciadoAsync();
        await s.AgregarAsync("Guardado", true);
        var frio = Nuevo(new CanalTodoFalso());

        await frio.AgregarAsync("Apurado", true);

        await frio.IniciarAsync();
        Assert.Equal(["Guardado"], frio.Estado.Actual!.Renglones.Select(r => r.Texto));
    }

    [Fact]
    public async Task RecargaLenta_NoDeshaceUnCambioHechoMientras()
    {
        var controlado = new AlmacenTodoControlado(_almacen);
        var s = new TodoHoyService(controlado, _canal, new NotasService(_notasRepo, _tiempo), _tiempo);
        await s.IniciarAsync();
        await s.AgregarAsync("Llamar", true);
        var id = s.Estado.Actual!.Renglones[0].Id;

        controlado.Freno = new TaskCompletionSource();
        var recarga = _canal.CambiarAfueraAsync();   // volvió a la pestaña: empieza a recargar
        await s.AlternarAsync(id);                   // y mientras tanto tacha
        controlado.Freno.SetResult();
        await recarga;

        Assert.True(s.Estado.Actual!.Renglones[0].Hecho);
    }
}
