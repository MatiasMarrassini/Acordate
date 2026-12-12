namespace Acordate.Services.Ia;

public enum AccionIa { Corregir, Aclarar, Resumir, PasarALista }

/// <summary>Las acciones de «Mejorar con IA» y las instrucciones que se mandan con cada una.</summary>
public static class AccionesIa
{
    public static readonly AccionIa[] Todas = [AccionIa.Corregir, AccionIa.Aclarar, AccionIa.Resumir, AccionIa.PasarALista];

    private const string Base =
        "Sos un asistente que edita notas personales escritas en castellano rioplatense. " +
        "Mantené el idioma, el voseo y el sentido del texto; no agregues información que no esté. " +
        "Respondé solo con el texto resultante, sin comillas, sin explicaciones y sin formato Markdown. ";

    public static string Nombre(AccionIa a) => a switch
    {
        AccionIa.Corregir => "Corregir",
        AccionIa.Aclarar => "Hacer más claro",
        AccionIa.Resumir => "Resumir",
        _ => "Pasar a lista",
    };

    /// <summary>La clave corta para la interfaz (data-test).</summary>
    public static string Clave(AccionIa a) => a switch
    {
        AccionIa.Corregir => "corregir",
        AccionIa.Aclarar => "aclarar",
        AccionIa.Resumir => "resumir",
        _ => "lista",
    };

    public static string Instrucciones(AccionIa a) => Base + a switch
    {
        AccionIa.Corregir => "Corregí la ortografía, los tildes, la puntuación y la gramática, cambiando lo mínimo.",
        AccionIa.Aclarar => "Reescribilo para que sea más claro y fácil de leer, sin alargarlo de más.",
        AccionIa.Resumir => "Resumilo en pocas oraciones, con lo más importante.",
        _ => "Convertilo en una lista de puntos breves: una línea por ítem, sin viñetas, guiones ni números al principio.",
    };
}
