using Acordate.Services;

namespace Acordate.Tests.Services;

public class ReordenarTests
{
    private static readonly string[] Lista = ["a", "b", "c", "d"];

    [Fact] public void Mover_HaciaAbajo() => Assert.Equal(["b", "c", "a", "d"], Reordenar.Mover(Lista, 0, 2));
    [Fact] public void Mover_HaciaArriba() => Assert.Equal(["a", "d", "b", "c"], Reordenar.Mover(Lista, 3, 1));
    [Fact] public void Mover_MismoLugar_SinCambios() => Assert.Equal(Lista, Reordenar.Mover(Lista, 1, 1));
    [Fact] public void Mover_FueraDeRango_SinCambios()
    {
        Assert.Equal(Lista, Reordenar.Mover(Lista, -1, 2));
        Assert.Equal(Lista, Reordenar.Mover(Lista, 1, 4));
    }
}
