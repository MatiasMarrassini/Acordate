using Acordate.Layout;
using Acordate.Models;

namespace Acordate.Tests.Layout;

/// <summary>Tanda E2, punto 17: pestañas que se ocultan y se reordenan.</summary>
public class NavItemsTests
{
    private static List<string> Claves(Configuracion c) => NavItems.Visibles(c).Select(n => n.Clave).ToList();

    [Fact]
    public void PorDefecto_TodasEnElOrdenDeSiempre() =>
        Assert.Equal(["inicio", "calendario", "recordatorios", "notas", "etiquetas", "hoy", "constancia"], Claves(new Configuracion()));

    [Fact]
    public void ConOrden_LasNombradasPrimeroYLasDemasAlFinal() =>
        Assert.Equal(["inicio", "notas", "calendario", "recordatorios", "etiquetas", "hoy", "constancia"],
            Claves(new Configuracion { OrdenPestanas = ["notas", "calendario", "inventada"] }));

    [Fact]
    public void Ocultas_NoAparecen_PeroInicioSiempre() =>
        Assert.Equal(["inicio", "recordatorios", "notas", "etiquetas", "hoy", "constancia"],
            Claves(new Configuracion { PestanasOcultas = ["calendario", "inicio", "inventada"] }));

    [Fact]
    public void Inicio_SiempreEsLaPrimera() =>
        Assert.Equal("inicio", Claves(new Configuracion { OrdenPestanas = ["notas", "inicio"] })[0]);
}
