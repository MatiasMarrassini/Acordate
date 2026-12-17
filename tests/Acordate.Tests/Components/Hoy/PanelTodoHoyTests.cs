using Acordate.Components.Hoy;
using Acordate.Models;
using Acordate.Services;
using Acordate.Storage;
using Acordate.Tests.Fakes;
using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using MudBlazor;

namespace Acordate.Tests.Components.Hoy;

public class PanelTodoHoyTests : MudBunitContext
{
    private readonly FakeTimeProvider _tiempo = new(new DateTimeOffset(2026, 12, 17, 10, 0, 0, TimeSpan.Zero));
    private readonly AlmacenTodoEnMemoria _almacen = new();
    private readonly RepositorioEnMemoria<Nota> _notas = new();
    private readonly TodoHoyService _todo;

    public PanelTodoHoyTests()
    {
        _todo = new TodoHoyService(_almacen, new CanalTodoFalso(), new NotasService(_notas, _tiempo), _tiempo);
        Services.AddSingleton<TimeProvider>(_tiempo);
        Services.AddSingleton(_todo);
        Render<MudPopoverProvider>();
    }

    private IRenderedComponent<PanelTodoHoy> Panel()
    {
        _todo.IniciarAsync().GetAwaiter().GetResult();
        return Render<PanelTodoHoy>();
    }

    private static void Escribir(IRenderedComponent<PanelTodoHoy> cut, string texto)
    {
        var input = cut.Find("[data-test=todo-nuevo]");
        input.Input(texto);
        input.KeyDown(new KeyboardEventArgs { Key = "Enter" });
    }

    [Fact]
    public void EscribirYEnter_AgregaTarea()
    {
        var cut = Panel();
        Escribir(cut, "Llamar");

        var renglon = cut.Find("[data-todo]");
        Assert.Contains("Llamar", renglon.TextContent);
        Assert.NotNull(renglon.QuerySelector("[role=checkbox]"));
        Assert.Equal("", cut.Find("[data-test=todo-nuevo]").GetAttribute("value") ?? "");
    }

    [Fact]
    public void TipoTexto_AgregaConPunto()
    {
        var cut = Panel();
        cut.Find("[data-test=todo-tipo]").Click();
        Assert.Equal("false", cut.Find("[data-test=todo-tipo]").GetAttribute("aria-pressed"));

        Escribir(cut, "tel 1234");

        var renglon = cut.Find("[data-todo]");
        Assert.NotNull(renglon.QuerySelector(".punto"));
        Assert.Null(renglon.QuerySelector("[role=checkbox]"));
    }

    [Fact]
    public void TildarTarea_LaTacha()
    {
        var cut = Panel();
        Escribir(cut, "Llamar");
        cut.Find("[data-todo] [role=checkbox]").Click();

        Assert.Contains("hecho", cut.Find("[data-todo] .texto").ClassList);
    }

    [Fact]
    public void MandarANotas_Deshabilitado_SiVacio()
    {
        var cut = Panel();
        Assert.True(cut.Find("[data-test=todo-a-notas]").HasAttribute("disabled"));
    }

    [Fact]
    public void MandarANotas_EsSoloIcono_ConNombre()
    {
        var boton = Panel().Find("[data-test=todo-a-notas]");
        Assert.Equal("Mandar a Notas", boton.GetAttribute("aria-label"));
        Assert.DoesNotContain("Mandar", boton.TextContent);
    }

    [Fact]
    public async Task MandarANotas_CreaLaNota()
    {
        var cut = Panel();
        Escribir(cut, "Llamar");
        cut.Find("[data-test=todo-a-notas]").Click();

        Assert.Single(await _notas.ObtenerTodosAsync());
        Assert.Empty(cut.FindAll("[data-todo]"));
    }

    [Fact]
    public void EditarTexto_LoCambia()
    {
        var cut = Panel();
        Escribir(cut, "Llamr");
        cut.Find("[data-todo] .texto").Click();
        var editar = cut.Find("[data-test=todo-editar]");
        editar.Input("Llamar");
        editar.KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.Equal("Llamar", cut.Find("[data-todo] .texto").TextContent.Trim());
    }

    private void ConPendienteDeAyer()
    {
        _almacen.GuardarAsync(new EstadoTodo
        {
            Actual = new DiaTodo { Fecha = new DateOnly(2026, 12, 16), Renglones = [new RenglonTodo { Texto = "Comprar yerba", EsTarea = true }] },
        }).GetAwaiter().GetResult();
    }

    [Fact]
    public void ConPendientes_MuestraElAviso()
    {
        ConPendienteDeAyer();
        var cut = Panel();
        Assert.Contains("Ayer te quedó 1 cosa", cut.Find("[data-test=todo-pendientes]").TextContent);
    }

    [Fact]
    public void Pasar_LasTraeAHoy()
    {
        ConPendienteDeAyer();
        var cut = Panel();
        cut.Find("[data-test=todo-pasar]").Click();

        Assert.Empty(cut.FindAll("[data-test=todo-pendientes]"));
        Assert.Contains("Comprar yerba", cut.Find("[data-todo]").TextContent);
    }

    [Fact]
    public void Descartar_SacaElAviso()
    {
        ConPendienteDeAyer();
        var cut = Panel();
        cut.Find("[data-test=todo-descartar]").Click();

        Assert.Empty(cut.FindAll("[data-test=todo-pendientes]"));
        Assert.Empty(_todo.Estado.Pendientes);
    }

    [Fact]
    public void CargaDespuesDeDibujar_MuestraLoGuardado()
    {
        // Hoy dibuja el panel antes de que termine de cargar lo guardado.
        ConPendienteDeAyer();
        _almacen.GuardarAsync(new EstadoTodo
        {
            Actual = new DiaTodo { Fecha = new DateOnly(2026, 12, 16), Renglones = [new RenglonTodo { Texto = "Comprar yerba", EsTarea = true }] },
            UltimoEsTarea = false,
        }).GetAwaiter().GetResult();
        var cut = Render<PanelTodoHoy>();

        cut.InvokeAsync(() => _todo.IniciarAsync()).GetAwaiter().GetResult();

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-test=todo-pendientes]")));
        Assert.Equal("false", cut.Find("[data-test=todo-tipo]").GetAttribute("aria-pressed"));
    }
}
