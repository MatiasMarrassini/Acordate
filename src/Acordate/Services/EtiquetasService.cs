using System.Globalization;
using Acordate.Models;
using Acordate.Storage;

namespace Acordate.Services;

/// <summary>
/// Los tags (diseño de tags). La lista vive en la Configuración; recordatorios y notas guardan ids, así renombrar
/// o cambiar el color es un solo cambio. Los nombres no distinguen mayúsculas ni tildes.
/// </summary>
public sealed class EtiquetasService(
    ConfiguracionService cfg,
    IRepositorio<Recordatorio> recordatorios,
    IRepositorio<Nota> notas,
    RecordatoriosService svcRecordatorios,
    NotasService svcNotas)
{
    public const int LargoMaximo = 30;
    public static IReadOnlyList<string> Paleta { get; } = ["rojo", "naranja", "amarillo", "verde", "turquesa", "azul", "violeta", "gris"];

    private const CompareOptions SinDistinguir = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;
    private static readonly StringComparer Orden = StringComparer.Create(CultureInfo.InvariantCulture, SinDistinguir);

    public event Action? Cambio
    {
        add => cfg.Cambio += value;
        remove => cfg.Cambio -= value;
    }

    public IReadOnlyList<Etiqueta> Todas => cfg.Actual.Etiquetas.OrderBy(e => e.Nombre, Orden).ToList();

    public Etiqueta? Obtener(Guid id) => cfg.Actual.Etiquetas.FirstOrDefault(e => e.Id == id);

    public Etiqueta? Buscar(string nombre)
    {
        var n = nombre?.Trim() ?? "";
        return cfg.Actual.Etiquetas.FirstOrDefault(e => Iguales(e.Nombre, n));
    }

    /// <summary>Las que contienen el texto (todas si está vacío), sin las excluidas; hasta 8.</summary>
    public IReadOnlyList<Etiqueta> Sugerir(string texto, IEnumerable<Guid> excluir)
    {
        var fuera = excluir.ToHashSet();
        var t = texto?.Trim() ?? "";
        return Todas.Where(e => !fuera.Contains(e.Id) && (t.Length == 0 || Texto.Contiene(e.Nombre, t))).Take(8).ToList();
    }

    /// <summary>El tag con ese nombre, o uno nuevo con el color menos usado. Null si el nombre no es válido.</summary>
    public async Task<Etiqueta?> ObtenerOCrearAsync(string nombre)
    {
        var n = nombre?.Trim() ?? "";
        if (!Valido(n)) return null;
        if (Buscar(n) is { } existente) return existente;

        var usados = cfg.Actual.Etiquetas.GroupBy(e => e.Color).ToDictionary(g => g.Key, g => g.Count());
        var color = Paleta.OrderBy(c => usados.GetValueOrDefault(c)).ThenBy(c => Paleta.ToList().IndexOf(c)).First();
        var nueva = new Etiqueta(Guid.NewGuid(), n, color);
        await cfg.ActualizarAsync(c => c with { Etiquetas = [.. c.Etiquetas, nueva] });
        return nueva;
    }

    /// <summary>False si el nombre no es válido o ya lo usa otro tag.</summary>
    public async Task<bool> RenombrarAsync(Guid id, string nombre)
    {
        var n = nombre?.Trim() ?? "";
        if (!Valido(n) || Obtener(id) is null) return false;
        if (cfg.Actual.Etiquetas.Any(e => e.Id != id && Iguales(e.Nombre, n))) return false;
        await Reemplazar(id, e => e with { Nombre = n });
        return true;
    }

    public Task CambiarColorAsync(Guid id, string color) =>
        Paleta.Contains(color) ? Reemplazar(id, e => e with { Color = color }) : Task.CompletedTask;

    /// <summary>Borra el tag y lo saca de todos los recordatorios y notas.</summary>
    public async Task BorrarAsync(Guid id)
    {
        foreach (var r in await recordatorios.ObtenerTodosAsync())
            if (r.Etiquetas.Remove(id)) await recordatorios.GuardarAsync(r);
        foreach (var n in await notas.ObtenerTodosAsync())
            if (n.Etiquetas.Remove(id)) await notas.GuardarAsync(n);
        await cfg.ActualizarAsync(c => c with { Etiquetas = c.Etiquetas.Where(e => e.Id != id).ToList() });
        svcRecordatorios.AvisarCambio();
        svcNotas.AvisarCambio();
    }

    /// <summary>Recordatorios (también archivados) y notas que lo usan.</summary>
    public async Task<int> ContarUsosAsync(Guid id) =>
        (await recordatorios.ObtenerTodosAsync()).Count(r => r.Etiquetas.Contains(id))
        + (await notas.ObtenerTodosAsync()).Count(n => n.Etiquetas.Contains(id));

    private Task Reemplazar(Guid id, Func<Etiqueta, Etiqueta> cambio) =>
        cfg.ActualizarAsync(c => c with { Etiquetas = c.Etiquetas.Select(e => e.Id == id ? cambio(e) : e).ToList() });

    private static bool Valido(string n) => n.Length is > 0 and <= LargoMaximo;

    private static bool Iguales(string a, string b) =>
        CultureInfo.InvariantCulture.CompareInfo.Compare(a, b, SinDistinguir) == 0;
}
