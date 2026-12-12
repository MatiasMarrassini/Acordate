using Acordate.Models;
using Acordate.Services;

namespace Acordate.Tests.Services;

public class FormatoNotaTests
{
    private static Nota N(string titulo, string cuerpo = "") => new() { Id = Guid.NewGuid(), Titulo = titulo, Cuerpo = cuerpo };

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
