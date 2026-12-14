using Acordate.Services;

namespace Acordate.Tests.Services;

/// <summary>Landing, tarea 3: el primer nombre de la cuenta de Google para el saludo.</summary>
public class PrimerNombreTests
{
    [Theory]
    [InlineData("Matías Ezequiel Marrassini", "Matías")]
    [InlineData("  Lucía ", "Lucía")]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public void PrimerNombre(string? completo, string? esperado) => Assert.Equal(esperado, Saludo.PrimerNombre(completo));
}
