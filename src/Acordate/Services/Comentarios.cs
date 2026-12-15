namespace Acordate.Services;

/// <summary>Los mails de «Ayuda y comentarios»: sugerencias y problemas, a alias distintos para filtrarlos.</summary>
public static class Comentarios
{
    public const string CorreoSugerencias = "marrassinimatias+acordate-sugerencias@gmail.com";
    public const string CorreoProblemas = "marrassinimatias+acordate-bugs@gmail.com";

    public static string EnlaceSugerencia() => Mailto(CorreoSugerencias, "Sugerencia para Acordate",
        "Contame tu idea: qué te gustaría que haga Acordate y para qué te serviría.\n\n");

    public static string EnlaceProblema(string? navegador, DateOnly fecha) => Mailto(CorreoProblemas, "Problema en Acordate",
        "Qué pasó:\n\n\nQué esperabas que pasara:\n\n\nCómo hacer que pase de nuevo:\n\n\n" +
        $"---\nNavegador: {(string.IsNullOrWhiteSpace(navegador) ? "desconocido" : navegador)}\nFecha: {fecha:dd/MM/yyyy}\n");

    // Uri.EscapeDataString deja el + del alias tal cual en la dirección y codifica espacios como %20 (los programas de correo no entienden +).
    private static string Mailto(string correo, string asunto, string cuerpo) =>
        $"mailto:{correo}?subject={Uri.EscapeDataString(asunto)}&body={Uri.EscapeDataString(cuerpo.Replace("\n", "\r\n"))}";
}
