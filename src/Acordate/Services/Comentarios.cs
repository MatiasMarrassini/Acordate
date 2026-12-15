namespace Acordate.Services;

/// <summary>Con qué se abre el mail: muchos no tienen un programa de correo configurado y el mailto no hace nada.</summary>
public enum CorreoCon { Gmail, Outlook, Programa }

/// <summary>Los mails de «Ayuda y comentarios»: sugerencias y problemas, a alias distintos para filtrarlos.</summary>
public static class Comentarios
{
    public const string CorreoSugerencias = "marrassinimatias+acordate-sugerencias@gmail.com";
    public const string CorreoProblemas = "marrassinimatias+acordate-bugs@gmail.com";

    public static string EnlaceSugerencia(CorreoCon con = CorreoCon.Programa) => Enlace(con, CorreoSugerencias, "Sugerencia para Acordate",
        "Contame tu idea: qué te gustaría que haga Acordate y para qué te serviría.\n\n");

    public static string EnlaceProblema(string? navegador, DateOnly fecha, CorreoCon con = CorreoCon.Programa) => Enlace(con, CorreoProblemas, "Problema en Acordate",
        "Qué pasó:\n\n\nQué esperabas que pasara:\n\n\nCómo hacer que pase de nuevo:\n\n\n" +
        $"---\nNavegador: {(string.IsNullOrWhiteSpace(navegador) ? "desconocido" : navegador)}\nFecha: {fecha:dd/MM/yyyy}\n");

    private static string Enlace(CorreoCon con, string correo, string asunto, string cuerpo) => con switch
    {
        // En una dirección web el + se leería como espacio: va codificado (%2B).
        CorreoCon.Gmail => $"https://mail.google.com/mail/?view=cm&fs=1&to={Uri.EscapeDataString(correo)}&su={Uri.EscapeDataString(asunto)}&body={Uri.EscapeDataString(cuerpo)}",
        CorreoCon.Outlook => $"https://outlook.live.com/mail/0/deeplink/compose?to={Uri.EscapeDataString(correo)}&subject={Uri.EscapeDataString(asunto)}&body={Uri.EscapeDataString(cuerpo)}",
        _ => Mailto(correo, asunto, cuerpo),
    };

    // Uri.EscapeDataString deja el + del alias tal cual en la dirección y codifica espacios como %20 (los programas de correo no entienden +).
    private static string Mailto(string correo, string asunto, string cuerpo) =>
        $"mailto:{correo}?subject={Uri.EscapeDataString(asunto)}&body={Uri.EscapeDataString(cuerpo.Replace("\n", "\r\n"))}";
}
