using System.Globalization;
using System.Text.Json;
using Acordate.Models;

namespace Acordate.Services.Ia;

/// <summary>
/// Instrucciones de los usos de la tanda C2 y lectura de lo que devuelve la IA. Lógica pura:
/// lo que no se puede leer da null o vacío, nunca una excepción.
/// </summary>
public static class RespuestasIa
{
    public const string Invalida = "La IA no devolvió una respuesta válida.";
    public const int MaxPasos = 10;
    public const int LargoMaximoPaso = 200;

    private static readonly string[] Dias = ["domingo", "lunes", "martes", "miércoles", "jueves", "viernes", "sábado"];

    /// <summary>«sábado 2026-12-12»: lo que la IA necesita para entender «mañana» o «el finde».</summary>
    public static string Hoy(DateOnly hoy) => $"{Dias[(int)hoy.DayOfWeek]} {hoy:yyyy-MM-dd}";

    public static string InstruccionesCarga(DateOnly hoy) =>
        $"Hoy es {Hoy(hoy)}. Convertí el texto del usuario en un recordatorio. " +
        "Respondé solo con un objeto JSON, sin texto alrededor: " +
        "{\"titulo\": string, \"fecha\": \"yyyy-MM-dd\" o null, \"hora\": \"HH:mm\" o null, \"importancia\": \"baja\"|\"media\"|\"alta\"|\"urgente\" o null}. " +
        "El título es la tarea, corta y en castellano, sin la fecha ni la hora. Si el texto no dice un día, la fecha es null. No inventes nada.";

    public const string InstruccionesPasos =
        "Proponé los pasos concretos para cumplir este recordatorio, en castellano rioplatense. " +
        "Respondé solo con los pasos, uno por línea, sin viñetas ni números ni texto extra. Como mucho 8 pasos, cortos.";

    public static string InstruccionesFechas(DateOnly hoy) =>
        $"Hoy es {Hoy(hoy)}. Buscá en la nota las líneas que piden hacer algo en un día o momento, aunque no lo digan exacto " +
        "(«la semana que viene», «antes de fin de mes», «el finde»). " +
        "Respondé solo con un arreglo JSON, sin texto alrededor: " +
        "[{\"linea\": la línea tal cual, \"titulo\": la tarea corta, \"fecha\": \"yyyy-MM-dd\", \"hora\": \"HH:mm\" o null}]. " +
        "Si no hay ninguna, respondé [].";

    public static CargaRapida? LeerCarga(string respuesta)
    {
        using var doc = Parsear(respuesta, '{', '}');
        if (doc?.RootElement is not { ValueKind: JsonValueKind.Object } o) return null;
        return Carga(o);
    }

    public static IReadOnlyList<string> LeerPasos(string respuesta)
    {
        var vistos = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
        var pasos = new List<string>();
        foreach (var crudo in (respuesta ?? "").Split('\n'))
        {
            var paso = SinVineta(crudo.Trim());
            if (paso.Length is 0 or > LargoMaximoPaso || !vistos.Add(paso)) continue;
            pasos.Add(paso);
            if (pasos.Count == MaxPasos) break;
        }
        return pasos;
    }

    public static IReadOnlyList<SugerenciaNota> LeerFechas(string respuesta)
    {
        using var doc = Parsear(respuesta, '[', ']');
        if (doc?.RootElement is not { ValueKind: JsonValueKind.Array } arreglo) return [];
        var lista = new List<SugerenciaNota>();
        foreach (var e in arreglo.EnumerateArray())
        {
            if (e.ValueKind != JsonValueKind.Object || Texto(e, "linea") is not { } linea) continue;
            if (Carga(e) is not { Fecha: not null } carga) continue;
            lista.Add(new SugerenciaNota(lista.Count, linea, carga));
        }
        return lista;
    }

    // ---- Lectura ----

    /// <summary>Del primer «{» (o «[») al último «}» (o «]»): saca los ```json y el texto que la IA agregue alrededor.</summary>
    private static JsonDocument? Parsear(string? respuesta, char abre, char cierra)
    {
        var s = respuesta ?? "";
        var i = s.IndexOf(abre);
        var j = s.LastIndexOf(cierra);
        if (i < 0 || j <= i) return null;
        try { return JsonDocument.Parse(s[i..(j + 1)]); }
        catch (JsonException) { return null; }
    }

    private static CargaRapida? Carga(JsonElement o)
    {
        var titulo = Texto(o, "titulo");
        if (titulo is null) return null;
        var fecha = DateOnly.TryParseExact(Texto(o, "fecha"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var f) ? f : (DateOnly?)null;
        var hora = TimeOnly.TryParseExact(Texto(o, "hora"), ["HH:mm", "H:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var h) ? h : (TimeOnly?)null;
        var importancia = Texto(o, "importancia")?.ToLowerInvariant() switch
        {
            "baja" => Importancia.Baja,
            "media" => Importancia.Media,
            "alta" => Importancia.Alta,
            "urgente" => Importancia.Urgente,
            _ => (Importancia?)null,
        };
        var tipo = fecha is not null || importancia >= Importancia.Alta ? TipoRecordatorio.Importante : TipoRecordatorio.General;
        return new CargaRapida(titulo, tipo, fecha, fecha is null ? null : hora, null, importancia) { DiaExplicito = fecha is not null };
    }

    private static string? Texto(JsonElement o, string campo) =>
        o.TryGetProperty(campo, out var v) && v.ValueKind == JsonValueKind.String && v.GetString()!.Trim() is { Length: > 0 } t ? t : null;

    private static string SinVineta(string linea)
    {
        var s = linea.TrimStart('-', '•', '*', '·', ' ', '\t');
        var k = 0;
        while (k < s.Length && char.IsDigit(s[k])) k++;
        if (k > 0 && k < s.Length && (s[k] == '.' || s[k] == ')')) s = s[(k + 1)..];
        return s.Trim();
    }
}
