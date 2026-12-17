using Acordate.Services;

namespace Acordate.Tests.Services;

public class RutaPaginaTests
{
    [Fact] public void SinConsulta() => Assert.Equal("hoy", RutaPagina.Clave("hoy?v=3"));
    [Fact] public void SinAncla() => Assert.Equal("notas", RutaPagina.Clave("notas#x"));
    [Fact] public void SinBarraFinal() => Assert.Equal("configuracion", RutaPagina.Clave("configuracion/"));
    [Fact] public void Vacia() => Assert.Equal("", RutaPagina.Clave(""));
    [Fact] public void ConSubruta() => Assert.Equal("notas/123", RutaPagina.Clave("notas/123?x=1"));
}
