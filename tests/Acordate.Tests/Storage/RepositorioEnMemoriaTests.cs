using Acordate.Models;
using Acordate.Storage;

namespace Acordate.Tests.Storage;

public class RepositorioEnMemoriaTests
{
    private static Nota NuevaNota(string titulo) => new() { Id = Guid.NewGuid(), Titulo = titulo };

    [Fact]
    public async Task Guardar_LuegoObtener_DevuelveLaEntidad()
    {
        var repo = new RepositorioEnMemoria<Nota>();
        var nota = NuevaNota("Películas");
        await repo.GuardarAsync(nota);

        var leida = await repo.ObtenerAsync(nota.Id);

        Assert.NotNull(leida);
        Assert.Equal("Películas", leida.Titulo);
    }

    [Fact]
    public async Task Guardar_DosVecesMismoId_Actualiza()
    {
        var repo = new RepositorioEnMemoria<Nota>();
        var nota = NuevaNota("viejo");
        await repo.GuardarAsync(nota);
        await repo.GuardarAsync(new Nota { Id = nota.Id, Titulo = "nuevo" });

        var todas = await repo.ObtenerTodosAsync();

        Assert.Single(todas);
        Assert.Equal("nuevo", todas[0].Titulo);
    }

    [Fact]
    public async Task Borrar_QuitaLaEntidad()
    {
        var repo = new RepositorioEnMemoria<Nota>();
        var nota = NuevaNota("x");
        await repo.GuardarAsync(nota);

        await repo.BorrarAsync(nota.Id);

        Assert.Null(await repo.ObtenerAsync(nota.Id));
    }

    [Fact]
    public async Task ReemplazarTodos_DejaSoloLasNuevas()
    {
        var repo = new RepositorioEnMemoria<Nota>();
        await repo.GuardarAsync(NuevaNota("a"));
        await repo.GuardarAsync(NuevaNota("b"));

        await repo.ReemplazarTodosAsync([NuevaNota("c")]);

        var todas = await repo.ObtenerTodosAsync();
        Assert.Single(todas);
        Assert.Equal("c", todas[0].Titulo);
    }
}
