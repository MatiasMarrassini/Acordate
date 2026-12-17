using System.Text.Json.Nodes;
using Acordate.Models;

namespace Acordate.Services;

/// <summary>Reglas del «To do de hoy»: el cambio de día, pasar lo pendiente y armar la nota.</summary>
public static class TodoHoy
{
    /// <summary>Lo que sigue pendiente: todo menos las tareas tachadas.</summary>
    public static bool Queda(RenglonTodo r) => !(r.EsTarea && r.Hecho);

    /// <summary>
    /// Si el To do es de un día anterior, pasa a pendientes (salvo que no le quede nada) y arranca uno vacío para hoy.
    /// Devuelve si cambió algo.
    /// </summary>
    public static bool AlAbrir(EstadoTodo e, DateOnly hoy)
    {
        var cambio = false;
        if (e.Actual is { } actual && actual.Fecha != hoy)
        {
            if (actual.Renglones.Any(Queda)) e.Pendientes.Add(actual);
            e.Actual = null;
        }
        if (e.Actual is null)
        {
            e.Actual = new DiaTodo { Fecha = hoy };
            cambio = true;
        }
        var antes = e.Pendientes.Count;
        e.Pendientes = e.Pendientes.Where(d => d.Renglones.Any(Queda)).OrderBy(d => d.Fecha).ToList();
        return cambio || e.Pendientes.Count != antes;
    }

    public static int CosasPendientes(EstadoTodo e) => e.Pendientes.Sum(d => d.Renglones.Count(Queda));

    /// <summary>Lo que quedó de días anteriores va al final del To do de hoy, en orden de fecha.</summary>
    public static void PasarAHoy(EstadoTodo e)
    {
        var actual = e.Actual ?? throw new InvalidOperationException("Sin To do de hoy.");
        foreach (var d in e.Pendientes.OrderBy(d => d.Fecha))
            foreach (var r in d.Renglones.Where(Queda))
                actual.Renglones.Add(new RenglonTodo { Texto = r.Texto, EsTarea = r.EsTarea });
        e.Pendientes.Clear();
    }

    public static string TituloNota(DateOnly fecha) => $"To do {fecha:dd/MM/yyyy}";

    /// <summary>Delta de Quill para la nota: las tareas como checklist (tildadas si se tacharon), el texto como párrafos.</summary>
    public static string Documento(DiaTodo d)
    {
        var ops = new JsonArray();
        foreach (var r in d.Renglones)
        {
            if (r.Texto.Length > 0) ops.Add(new JsonObject { ["insert"] = r.Texto });
            var salto = new JsonObject { ["insert"] = "\n" };
            if (r.EsTarea) salto["attributes"] = new JsonObject { ["list"] = r.Hecho ? "checked" : "unchecked" };
            ops.Add(salto);
        }
        if (ops.Count == 0) ops.Add(new JsonObject { ["insert"] = "\n" });
        return new JsonObject { ["ops"] = ops }.ToJsonString();
    }

    /// <summary>«Ayer te quedaron 3 cosas», «El 14/12 te quedó 1 cosa» o «Te quedaron 5 cosas de días anteriores».</summary>
    public static string AvisoPendientes(EstadoTodo e, DateOnly hoy)
    {
        var n = CosasPendientes(e);
        var verbo = n == 1 ? "te quedó" : "te quedaron";
        var cosas = n == 1 ? "1 cosa" : $"{n} cosas";
        if (e.Pendientes.Count > 1) return $"{char.ToUpper(verbo[0])}{verbo[1..]} {cosas} de días anteriores";
        var fecha = e.Pendientes.Single().Fecha;
        return fecha == hoy.AddDays(-1) ? $"Ayer {verbo} {cosas}" : $"El {fecha:dd/MM} {verbo} {cosas}";
    }
}
