namespace Acordate.Services;

public sealed record SugerenciaNota(int Linea, string TextoLinea, CargaRapida Carga);

/// <summary>Líneas de una nota que nombran un día: se sugieren como recordatorios (tanda B, sin IA). Lógica pura.</summary>
public static class SugerenciasNota
{
    /// <summary>Las líneas muy largas son párrafos, no pendientes: no se sugieren.</summary>
    public const int LargoMaximo = 200;

    public static IReadOnlyList<SugerenciaNota> Buscar(string textoPlano, DateOnly hoy, TimeOnly ahora) =>
        (textoPlano ?? "").Split('\n')
            .Select((linea, i) => (Linea: i, Texto: linea.TrimEnd('\r').Trim()))
            .Where(l => l.Texto.Length is > 0 and <= LargoMaximo)
            .Select(l => new SugerenciaNota(l.Linea, l.Texto, InterpreteRapido.Interpretar(l.Texto, hoy, ahora)))
            .Where(s => s.Carga.DiaExplicito && s.Carga.Titulo.Length > 0)
            .ToList();
}
