using Acordate.Services;

namespace Acordate.Tests.Services;

public class ComentariosTests
{
    [Fact]
    public void Sugerencia_VaAlAliasDeSugerenciasConAsunto()
    {
        var enlace = Comentarios.EnlaceSugerencia();

        Assert.StartsWith("mailto:marrassinimatias+acordate-sugerencias@gmail.com?subject=Sugerencia%20para%20Acordate&body=", enlace);
    }

    [Fact]
    public void Problema_LlevaLasPreguntasElNavegadorYLaFecha()
    {
        var enlace = Comentarios.EnlaceProblema("Mozilla/5.0 (Windows NT 10.0) Edg/140", new DateOnly(2026, 12, 14));

        Assert.StartsWith("mailto:marrassinimatias+acordate-bugs@gmail.com?subject=Problema%20en%20Acordate&body=", enlace);
        var cuerpo = Uri.UnescapeDataString(enlace[(enlace.IndexOf("&body=") + 6)..]);
        Assert.Contains("Qué pasó:", cuerpo);
        Assert.Contains("Qué esperabas que pasara:", cuerpo);
        Assert.Contains("Cómo hacer que pase de nuevo:", cuerpo);
        Assert.Contains("Navegador: Mozilla/5.0 (Windows NT 10.0) Edg/140", cuerpo);
        Assert.Contains("Fecha: 14/12/2026", cuerpo);
        // Espacios como %20 (no +) y sin caracteres que corten el enlace.
        Assert.DoesNotContain(" ", enlace);
        Assert.DoesNotContain("&", enlace[(enlace.IndexOf("&body=") + 6)..]);
    }

    [Fact]
    public void Problema_SinNavegador_DiceDesconocido()
    {
        var cuerpo = Uri.UnescapeDataString(Comentarios.EnlaceProblema(null, new DateOnly(2026, 1, 2)));

        Assert.Contains("Navegador: desconocido", cuerpo);
        Assert.Contains("Fecha: 02/01/2026", cuerpo);
    }
}
