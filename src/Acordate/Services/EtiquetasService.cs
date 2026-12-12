using System.Globalization;
using Acordate.Models;

namespace Acordate.Services;

/// <summary>
/// Los tags (diseño de tags). La lista vive en la Configuración; recordatorios y notas guardan ids, así renombrar
/// o cambiar el color es un solo cambio. Los nombres no distinguen mayúsculas ni tildes.
/// </summary>
public sealed class EtiquetasService(ConfiguracionService cfg, RecordatoriosService recordatorios, NotasService notas)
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

        // Se decide sobre la configuración vigente al guardar: dos pedidos seguidos («Crear» con doble click) dan un solo tag.
        Etiqueta? resultado = null;
        await cfg.ActualizarAsync(c =>
        {
            resultado = c.Etiquetas.FirstOrDefault(e => Iguales(e.Nombre, n));
            if (resultado is not null) return c;
            var usados = c.Etiquetas.GroupBy(e => e.Color).ToDictionary(g => g.Key, g => g.Count());
            var color = Paleta.OrderBy(p => usados.GetValueOrDefault(p)).ThenBy(p => Paleta.ToList().IndexOf(p)).First();
            resultado = new Etiqueta(Guid.NewGuid(), n, color);
            return c with { Etiquetas = [.. c.Etiquetas, resultado] };
        });
        return resultado;
    }

    /// <summary>Los ids de esos nombres, creando los que falten (los nombres no válidos se saltean).</summary>
    public async Task<IReadOnlyList<Guid>> ResolverAsync(IEnumerable<string> nombres)
    {
        var ids = new List<Guid>();
        foreach (var n in nombres)
            if (await ObtenerOCrearAsync(n) is { } e && !ids.Contains(e.Id)) ids.Add(e.Id);
        return ids;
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
        // Primero el tag (así nadie lo vuelve a mostrar) y después los ítems.
        await cfg.ActualizarAsync(c => c with { Etiquetas = c.Etiquetas.Where(e => e.Id != id).ToList() });
        await recordatorios.QuitarEtiquetaAsync(id);
        await notas.QuitarEtiquetaAsync(id);
    }

    /// <summary>Recordatorios (también archivados) y notas que lo usan.</summary>
    public async Task<int> ContarUsosAsync(Guid id) =>
        (await recordatorios.ObtenerTodosAsync()).Count(r => r.Etiquetas.Contains(id))
        + (await notas.ObtenerTodasAsync()).Count(n => n.Etiquetas.Contains(id));

    private Task Reemplazar(Guid id, Func<Etiqueta, Etiqueta> cambio) =>
        cfg.ActualizarAsync(c => c with { Etiquetas = c.Etiquetas.Select(e => e.Id == id ? cambio(e) : e).ToList() });

    private static bool Valido(string n) => n.Length is > 0 and <= LargoMaximo;

    private static bool Iguales(string a, string b) =>
        CultureInfo.InvariantCulture.CompareInfo.Compare(a, b, SinDistinguir) == 0;
}
