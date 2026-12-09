using Acordate.Models;
using Acordate.Services;

namespace Acordate.Tests.Services;

public class FormatoNotaTests
{
    private static Nota N(string titulo, string cuerpo = "") => new() { Id = Guid.NewGuid(), Titulo = titulo, Cuerpo = cuerpo };

    [Fact] public void Lineas_GuionAlPrincipio_EsVineta() =>
        Assert.Equal([new LineaNota(true, "Uncharted"), new LineaNota(true, "La La Land")],
                     FormatoNota.Lineas("- Uncharted\n-La La Land"));

    [Fact] public void Lineas_GuionConEspaciosAdelante_EsVineta() =>
        Assert.Equal(new LineaNota(true, "Regalo"), FormatoNota.Lineas("   - Regalo ")[0]);

    [Fact] public void Lineas_GuionEnElMedio_NoEsVineta() =>
        Assert.Equal(new LineaNota(false, "Ida - vuelta"), FormatoNota.Lineas("Ida - vuelta")[0]);

    [Fact] public void Lineas_GuionSolo_EsVinetaVacia() =>
        Assert.Equal(new LineaNota(true, ""), FormatoNota.Lineas("-")[0]);

    [Fact] public void Lineas_CrLf_YLineasVacias() =>
        Assert.Equal([new LineaNota(false, "Ideas"), new LineaNota(false, ""), new LineaNota(true, "Libro")],
                     FormatoNota.Lineas("Ideas\r\n\r\n- Libro"));

    [Fact]
    public void Filtrar_SinTildesNiMayusculas_EnTituloYCuerpo()
    {
        var notas = new[] { N("Películas"), N("Súper", "comprar PELÍCULA"), N("Ideas regalos") };
        Assert.Equal(["Películas", "Súper"], FormatoNota.Filtrar(notas, "pelicula").Select(n => n.Titulo));
    }

    [Fact]
    public void Filtrar_Vacia_DevuelveTodasEnElMismoOrden()
    {
        var notas = new[] { N("B"), N("A"), N("C") };
        Assert.Equal(["B", "A", "C"], FormatoNota.Filtrar(notas, "  ").Select(n => n.Titulo));
        Assert.Equal(["B", "A", "C"], FormatoNota.Filtrar(notas, null).Select(n => n.Titulo));
    }
}
