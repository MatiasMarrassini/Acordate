namespace Acordate.Tests;

public class HumoTests
{
    [Fact]
    public void ElProyectoDeLaAppEstaReferenciado() =>
        Assert.Equal("Acordate", typeof(Acordate.App).Assembly.GetName().Name);
}
