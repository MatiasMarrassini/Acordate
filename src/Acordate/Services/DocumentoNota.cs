using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Acordate.Models;

namespace Acordate.Services;

public enum TipoLinea { Texto, Titulo, Subtitulo, Vineta, Numerada, Tildable }

/// <summary>Un pedazo de texto con su formato. <see cref="Color"/> es uno de <see cref="DocumentoNota.ColoresTexto"/>;
/// <see cref="Imagen"/>, si está, es una imagen (data:image/…) en lugar de texto (tanda E4).</summary>
public sealed record Tramo(string Texto, bool Negrita = false, bool Cursiva = false, bool Subrayado = false, bool Tachado = false, string? Enlace = null,
    string? Color = null, string? Imagen = null);

public sealed record LineaNota(TipoLinea Tipo, IReadOnlyList<Tramo> Tramos, bool Tildada = false)
{
    public string Texto => string.Concat(Tramos.Select(t => t.Texto));
}

/// <summary>
/// El documento de una nota: el Delta de Quill (texto + atributos) leído en líneas y tramos, solo con los
/// formatos permitidos. Nunca produce HTML: las tarjetas lo dibujan con componentes. Lógica pura.
/// </summary>
public static partial class DocumentoNota
{
    private static readonly string[] EsquemasSeguros = ["http:", "https:", "mailto:"];

    /// <summary>Los 6 colores de texto (tanda E4): rojo, naranja, verde, azul, violeta y gris. Tienen que coincidir con acordate-editor.js.</summary>
    public static readonly IReadOnlyList<string> ColoresTexto = ["#e53935", "#fb8c00", "#43a047", "#1e88e5", "#8e24aa", "#757575"];

    /// <summary>Si el documento tiene alguna imagen válida: una nota con solo imágenes no está vacía (getText no las cuenta).</summary>
    public static bool TieneImagen(string? formato) =>
        formato is { } f && Ops(f) is { } ops && ops.Any(op => ImagenDe(op) is not null);

    /// <summary>Una descripción de recordatorio: con formato si lo tiene; si no, el texto como en una nota vieja.</summary>
    public static IReadOnlyList<LineaNota> LeerFormato(string? formato, string? textoPlano) =>
        formato is { } f && Ops(f) is { } ops ? LeerDelta(ops) : LeerTextoViejo(textoPlano);

    public static IReadOnlyList<LineaNota> Leer(Nota n)
    {
        if (n.Formato is { } f && Ops(f) is { } ops) return LeerDelta(ops);
        return LeerTextoViejo(n.Cuerpo);
    }

    /// <summary>Convierte una nota vieja (texto con líneas «-») en un Delta: esas líneas pasan a viñetas.</summary>
    public static string DesdeTextoPlano(string cuerpo)
    {
        var ops = new JsonArray();
        foreach (var linea in LeerTextoViejo(cuerpo))
        {
            if (linea.Texto.Length > 0) ops.Add(new JsonObject { ["insert"] = linea.Texto });
            var salto = new JsonObject { ["insert"] = "\n" };
            if (linea.Tipo == TipoLinea.Vineta) salto["attributes"] = new JsonObject { ["list"] = "bullet" };
            ops.Add(salto);
        }
        if (ops.Count == 0) ops.Add(new JsonObject { ["insert"] = "\n" });
        return new JsonObject { ["ops"] = ops }.ToJsonString();
    }

    public static string TextoPlano(string formato)
    {
        if (Ops(formato) is not { } ops) return "";
        var sb = new StringBuilder();
        foreach (var op in ops)
            if (Insert(op) is { } t) sb.Append(t);
        return sb.ToString().TrimEnd('\n');
    }

    /// <summary>La línea <paramref name="linea"/> (0-based) pasa de tildada a sin tildar o al revés; otra cosa no cambia.</summary>
    public static string AlternarTilde(string formato, int linea)
    {
        if (Ops(formato) is not { } ops) return formato;
        var actual = 0;
        foreach (var op in ops)
        {
            if (Insert(op) is not { } t) continue;
            foreach (var c in t)
            {
                if (c != '\n') continue;
                if (actual == linea)
                {
                    if (t == "\n" && op!["attributes"] is JsonObject atributos
                        && atributos["list"] is JsonValue v && v.TryGetValue<string>(out var lista) && lista is "checked" or "unchecked")
                    {
                        atributos["list"] = lista == "checked" ? "unchecked" : "checked";
                        return new JsonObject { ["ops"] = ops.DeepClone() }.ToJsonString();
                    }
                    return formato;
                }
                actual++;
            }
        }
        return formato;
    }

    // ---- Lectura ----

    private static JsonArray? Ops(string formato)
    {
        // Solo la forma esperada: un backup editado a mano puede traer cualquier JSON válido.
        try { return (JsonNode.Parse(formato) as JsonObject)?["ops"] as JsonArray; }
        catch (JsonException) { return null; }
    }

    private static string? Insert(JsonNode? op) =>
        op is JsonObject o && o["insert"] is JsonValue v && v.TryGetValue<string>(out var t) ? t : null;

    private static IReadOnlyList<LineaNota> LeerDelta(JsonArray ops)
    {
        var lineas = new List<LineaNota>();
        var tramos = new List<Tramo>();
        foreach (var op in ops)
        {
            if (Insert(op) is not { } texto)
            {
                // Las imágenes van como un tramo propio; otros embeds se ignoran.
                if (ImagenDe(op) is { } img) tramos.Add(new Tramo("", Imagen: img));
                continue;
            }
            var atributos = op!["attributes"] as JsonObject;
            var partes = texto.Split('\n');
            for (var i = 0; i < partes.Length; i++)
            {
                if (partes[i].Length > 0) tramos.Add(TramoDe(partes[i], atributos));
                if (i < partes.Length - 1)   // hubo un salto: cierra la línea con los atributos de este op
                {
                    lineas.Add(LineaDe(tramos, atributos));
                    tramos = [];
                }
            }
        }
        if (tramos.Count > 0) lineas.Add(new LineaNota(TipoLinea.Texto, tramos));
        return lineas;
    }

    private static Tramo TramoDe(string texto, JsonObject? a) => new(
        texto,
        Negrita: Bool(a, "bold"), Cursiva: Bool(a, "italic"), Subrayado: Bool(a, "underline"), Tachado: Bool(a, "strike"),
        Enlace: a?["link"] is JsonValue l && l.TryGetValue<string>(out var url) ? EnlaceSeguro(url) : null,
        Color: a?["color"] is JsonValue c && c.TryGetValue<string>(out var color)
            ? ColoresTexto.FirstOrDefault(x => string.Equals(x, color.Trim(), StringComparison.OrdinalIgnoreCase)) : null);

    private static readonly string[] TiposImagen = ["data:image/jpeg;base64,", "data:image/png;base64,", "data:image/webp;base64,", "data:image/gif;base64,"];

    private static string? ImagenDe(JsonNode? op) =>
        op is JsonObject o && o["insert"] is JsonObject e && e["image"] is JsonValue v && v.TryGetValue<string>(out var src)
        && TiposImagen.Any(t => src.StartsWith(t, StringComparison.OrdinalIgnoreCase)) ? src : null;

    private static LineaNota LineaDe(List<Tramo> tramos, JsonObject? a)
    {
        var header = a?["header"] is JsonValue h && h.TryGetValue<int>(out var n) ? n : 0;
        var lista = a?["list"] is JsonValue l && l.TryGetValue<string>(out var s) ? s : null;
        var tipo = lista switch
        {
            "bullet" => TipoLinea.Vineta,
            "ordered" => TipoLinea.Numerada,
            "checked" or "unchecked" => TipoLinea.Tildable,
            _ => header switch { 1 => TipoLinea.Titulo, 2 => TipoLinea.Subtitulo, _ => TipoLinea.Texto },
        };
        return new LineaNota(tipo, tramos, Tildada: lista == "checked");
    }

    private static bool Bool(JsonObject? a, string clave) =>
        a?[clave] is JsonValue v && v.TryGetValue<bool>(out var b) && b;

    /// <summary>
    /// Solo http, https y mailto. Un enlace sin esquema («google.com», como lo deja la barra de Quill) se toma
    /// como https: si no, sería un enlace relativo dentro de la app.
    /// </summary>
    private static string? EnlaceSeguro(string url)
    {
        url = url.Trim();
        if (TieneEsquema().IsMatch(url))
            return EsquemasSeguros.Any(e => url.StartsWith(e, StringComparison.OrdinalIgnoreCase)) ? url : null;
        return url.Length > 0 && !url.Contains(' ') && url.Contains('.') && !url.StartsWith('/') ? "https://" + url : null;
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"^[a-zA-Z][a-zA-Z0-9+.\-]*:")]
    private static partial System.Text.RegularExpressions.Regex TieneEsquema();

    private static IReadOnlyList<LineaNota> LeerTextoViejo(string? cuerpo) =>
        (cuerpo ?? "").Split('\n')
            .Select(l => l.TrimEnd('\r'))
            .Select(l => l.TrimStart().StartsWith('-')
                ? Linea(TipoLinea.Vineta, l.TrimStart()[1..].Trim())
                : Linea(TipoLinea.Texto, l))
            .ToList();

    private static LineaNota Linea(TipoLinea tipo, string texto) =>
        new(tipo, texto.Length == 0 ? [] : [new Tramo(texto)]);
}
