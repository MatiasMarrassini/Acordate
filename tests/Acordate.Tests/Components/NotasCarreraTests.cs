using Acordate.Components.Notas;
using Acordate.Models;
using Acordate.Services;
using Acordate.Storage;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using MudBlazor;

namespace Acordate.Tests.Components;

/// <summary>IndexedDB es asíncrona: fijar o cambiar el color puede cruzarse con el guardado automático.</summary>
public class NotasCarreraTests : MudBunitContext
{
    /// <summary>Repo cuya lectura queda trabada mientras <see cref="Trabar"/> está activo.</summary>
    private sealed class RepositorioConDemora(IRepositorio<Nota> interno) : IRepositorio<Nota>
    {
        public TaskCompletionSource? Trabar { get; set; }
        public Task<IReadOnlyList<Nota>> ObtenerTodosAsync() => interno.ObtenerTodosAsync();
        public async Task<Nota?> ObtenerAsync(Guid id)
        {
            // Copia, como IndexedDB: no comparte la instancia con el que la guarda después.
            var n = await interno.ObtenerAsync(id);
            var copia = n is null ? null : new Nota { Id = n.Id, Titulo = n.Titulo, Cuerpo = n.Cuerpo, Fijada = n.Fijada, Color = n.Color, CreadoEn = n.CreadoEn, ActualizadoEn = n.ActualizadoEn };
            if (Trabar is { } t) await t.Task;
            return copia;
        }
        public Task GuardarAsync(Nota entidad) => interno.GuardarAsync(entidad);
        public Task BorrarAsync(Guid id) => interno.BorrarAsync(id);
        public Task ReemplazarTodosAsync(IEnumerable<Nota> entidades) => interno.ReemplazarTodosAsync(entidades);
    }

    private readonly RepositorioEnMemoria<Nota> _interno = new();
    private readonly RepositorioConDemora _repo;
    private readonly FakeTimeProvider _tiempo = new(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));
    private readonly IRenderedComponent<MudDialogProvider> _dialogos;

    public NotasCarreraTests()
    {
        _repo = new RepositorioConDemora(_interno);
        Services.AddSingleton<TimeProvider>(_tiempo);
        Services.AddSingleton(new NotasService(_repo, _tiempo));
        Render<MudPopoverProvider>();
        _dialogos = Render<MudDialogProvider>();
    }

    [Fact]
    public void Editor_FijarJustoCuandoVenceLaPausa_NoPierdeElTexto()
    {
        var n = new Nota { Id = Guid.NewGuid(), Titulo = "Ideas", CreadoEn = new DateTime(2026, 12, 1), ActualizadoEn = new DateTime(2026, 12, 1) };
        _interno.GuardarAsync(n).GetAwaiter().GetResult();
        _ = _dialogos.InvokeAsync(() => AbrirNota.EditarAsync(Services.GetRequiredService<IDialogService>(), n.Id));
        _dialogos.WaitForElement("[data-test=titulo-nota]").Input("Ideas regalos");

        _repo.Trabar = new TaskCompletionSource();
        _dialogos.Find("[data-test=fijar-nota]").Click();        // la lectura del servicio queda trabada
        _tiempo.Advance(EditorNota.Pausa);                         // mientras tanto vence la pausa
        _repo.Trabar.SetResult();

        _dialogos.Find("[data-test=listo]").Click();
        _dialogos.WaitForAssertion(() =>
        {
            var g = _interno.ObtenerAsync(n.Id).GetAwaiter().GetResult()!;
            Assert.Equal(("Ideas regalos", true), (g.Titulo, g.Fijada));
        });
    }
}
