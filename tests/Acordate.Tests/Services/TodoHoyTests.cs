using System.Text.Json.Nodes;
using Acordate.Models;
using Acordate.Services;

namespace Acordate.Tests.Services;

public class TodoHoyTests
{
    private static readonly DateOnly Hoy = new(2026, 12, 17);
    private static DateOnly Dia(int d) => new(2026, 12, d);
    private static RenglonTodo Tarea(string t, bool hecho = false) => new() { Texto = t, EsTarea = true, Hecho = hecho };
    private static RenglonTodo Texto(string t) => new() { Texto = t };
    private static DiaTodo Del(int d, params RenglonTodo[] r) => new() { Fecha = Dia(d), Renglones = [.. r] };

    [Fact]
    public void AlAbrir_MismoDia_NoCambiaNada()
    {
        var e = new EstadoTodo { Actual = Del(17, Tarea("Llamar")) };
        Assert.False(TodoHoy.AlAbrir(e, Hoy));
        Assert.Empty(e.Pendientes);
        Assert.Single(e.Actual!.Renglones);
    }

    [Fact]
    public void AlAbrir_DiaNuevo_PasaLoViejoAPendientes()
    {
        var e = new EstadoTodo { Actual = Del(16, Tarea("Llamar")) };
        Assert.True(TodoHoy.AlAbrir(e, Hoy));
        Assert.Equal(Dia(16), Assert.Single(e.Pendientes).Fecha);
        Assert.Equal(Hoy, e.Actual!.Fecha);
        Assert.Empty(e.Actual.Renglones);
    }

    [Fact]
    public void AlAbrir_SoloTachadas_SeDescartaSolo()
    {
        var e = new EstadoTodo { Actual = Del(16, Tarea("Llamar", hecho: true)) };
        TodoHoy.AlAbrir(e, Hoy);
        Assert.Empty(e.Pendientes);
    }

    [Fact]
    public void AlAbrir_SinEstado_CreaElDeHoy()
    {
        var e = new EstadoTodo();
        Assert.True(TodoHoy.AlAbrir(e, Hoy));
        Assert.Equal(Hoy, e.Actual!.Fecha);
    }

    [Fact]
    public void AlAbrir_VariosDias_QuedanOrdenados()
    {
        var e = new EstadoTodo { Actual = Del(16, Tarea("B")), Pendientes = [Del(14, Tarea("A"))] };
        TodoHoy.AlAbrir(e, Hoy);
        Assert.Equal([Dia(14), Dia(16)], e.Pendientes.Select(d => d.Fecha));
    }

    private static EstadoTodo ConPendientes() => new()
    {
        Actual = Del(17),
        Pendientes = [Del(14, Tarea("A"), Tarea("B", hecho: true)), Del(15, Texto("tel"))],
    };

    [Fact]
    public void PasarAHoy_LlevaLoQueQuedaEnOrden()
    {
        var e = ConPendientes();
        TodoHoy.PasarAHoy(e);
        Assert.Equal(["A", "tel"], e.Actual!.Renglones.Select(r => r.Texto));
        Assert.Empty(e.Pendientes);
    }

    [Fact]
    public void CosasPendientes_NoCuentaTachadas() => Assert.Equal(2, TodoHoy.CosasPendientes(ConPendientes()));

    [Fact]
    public void TituloNota_UsaLaFecha() => Assert.Equal("To do 17/12/2026", TodoHoy.TituloNota(Hoy));

    [Fact]
    public void Documento_TareasComoChecklistYTextoComoParrafo()
    {
        var ops = JsonNode.Parse(TodoHoy.Documento(Del(17, Tarea("A", hecho: true), Texto("tel"))))!["ops"]!.AsArray();
        Assert.Equal(4, ops.Count);
        Assert.Equal("A", (string?)ops[0]!["insert"]);
        Assert.Equal("checked", (string?)ops[1]!["attributes"]!["list"]);
        Assert.Equal("tel", (string?)ops[2]!["insert"]);
        Assert.Equal("\n", (string?)ops[3]!["insert"]);
        Assert.Null(ops[3]!["attributes"]);
    }

    [Fact]
    public void Documento_TareaSinHacer_Unchecked()
    {
        var ops = JsonNode.Parse(TodoHoy.Documento(Del(17, Tarea("A"))))!["ops"]!.AsArray();
        Assert.Equal("unchecked", (string?)ops[1]!["attributes"]!["list"]);
    }

    [Fact]
    public void AvisoPendientes_Ayer() =>
        Assert.Equal("Ayer te quedaron 2 cosas", TodoHoy.AvisoPendientes(new EstadoTodo { Pendientes = [Del(16, Tarea("a"), Texto("b"))] }, Hoy));

    [Fact]
    public void AvisoPendientes_OtroDia() =>
        Assert.Equal("El 14/12 te quedaron 2 cosas", TodoHoy.AvisoPendientes(new EstadoTodo { Pendientes = [Del(14, Tarea("a"), Texto("b"))] }, Hoy));

    [Fact]
    public void AvisoPendientes_VariosDias() =>
        Assert.Equal("Te quedaron 2 cosas de días anteriores", TodoHoy.AvisoPendientes(ConPendientes(), Hoy));

    [Fact]
    public void AvisoPendientes_UnaCosa() =>
        Assert.Equal("Ayer te quedó 1 cosa", TodoHoy.AvisoPendientes(new EstadoTodo { Pendientes = [Del(16, Tarea("a"))] }, Hoy));
}
