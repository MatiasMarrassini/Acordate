namespace Acordate.Models;

public enum ProveedorIa { Gemini, OpenAi, Claude }

/// <summary>
/// La conexión con la IA. Se guarda aparte de la configuración (store "config", clave "ia")
/// para que la clave nunca entre en el backup.
/// </summary>
public sealed record ConexionIa
{
    public ProveedorIa Proveedor { get; init; }
    public string Clave { get; init; } = "";
    public string Modelo { get; init; } = "";
    /// <summary>La prueba de conexión salió bien: recién ahí la IA aparece en la app.</summary>
    public bool Probada { get; init; }
    /// <summary>Uso «Mejorar con IA» en las notas.</summary>
    public bool MejorarNotas { get; init; } = true;
    /// <summary>Uso «Entender con IA» en la carga rápida (tanda C2).</summary>
    public bool EntenderCargaRapida { get; init; }
    /// <summary>Uso «Sugerir pasos» en la checklist de un recordatorio (tanda C2).</summary>
    public bool SugerirPasos { get; init; }
    /// <summary>Uso «Buscar fechas con IA» en las notas (tanda C2).</summary>
    public bool FechasEnNotas { get; init; }
}
