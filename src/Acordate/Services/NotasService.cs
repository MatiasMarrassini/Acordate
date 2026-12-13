using Acordate.Models;
using Acordate.Services.Sync;
using Acordate.Storage;

namespace Acordate.Services;

/// <summary>Notas rápidas estilo Keep (diseño §10): se guardan solas y una nota vacía no queda.</summary>
public sealed class NotasService(IRepositorio<Nota> repo, TimeProvider tiempo, RegistroBorrados? borrados = null)
{
    public static readonly IReadOnlyList<string> Colores = ["rojo", "naranja", "amarillo", "verde", "azul", "violeta"];

    public event Action? Cambio;

    private DateTime Ahora => tiempo.GetLocalNow().DateTime;

    public async Task<IReadOnlyList<Nota>> ObtenerTodasAsync() =>
        FormatoNota.Ordenar(await repo.ObtenerTodosAsync());

    public Task<Nota?> ObtenerAsync(Guid id) => repo.ObtenerAsync(id);

    /// <summary>Avisa a las vistas que las notas cambiaron por fuera (la sincronización con Drive).</summary>
    public void AvisarCambio() => Cambio?.Invoke();

    /// <summary>Saca un tag de todas las notas (al borrarlo). No toca la fecha de edición.</summary>
    public async Task QuitarEtiquetaAsync(Guid etiqueta)
    {
        var cambio = false;
        foreach (var n in await repo.ObtenerTodosAsync())
            if (n.Etiquetas.Remove(etiqueta)) { await GuardarMarcadoAsync(n); cambio = true; }
        if (cambio) Cambio?.Invoke();
    }

    /// <summary>Una nota en memoria; no se guarda hasta que tenga texto.</summary>
    public Nota Nueva()
    {
        var ahora = Ahora;
        return new Nota { Id = Guid.NewGuid(), CreadoEn = ahora, ActualizadoEn = ahora };
    }

    public async Task GuardarAsync(Nota nota)
    {
        if (string.IsNullOrWhiteSpace(nota.Titulo) && string.IsNullOrWhiteSpace(nota.Cuerpo) && !DocumentoNota.TieneImagen(nota.Formato))
        {
            // Como en Keep: vaciar una nota la elimina, y una nueva vacía nunca se guarda.
            if (await repo.ObtenerAsync(nota.Id) is null) return;
            await repo.BorrarAsync(nota.Id);
            if (borrados is not null) await borrados.AnotarAsync(TipoBorrado.Nota, nota.Id);
            Cambio?.Invoke();
            return;
        }

        nota.ActualizadoEn = Ahora;
        if (nota.Color is not null && !Colores.Contains(nota.Color)) nota.Color = null;
        await GuardarMarcadoAsync(nota);
        Cambio?.Invoke();
    }

    public Task FijarAsync(Guid id, bool fijada) => ModificarAsync(id, n => n.Fijada = fijada);

    public Task CambiarColorAsync(Guid id, string? color) =>
        ModificarAsync(id, n => n.Color = color is not null && Colores.Contains(color) ? color : null);

    public async Task BorrarAsync(Guid id)
    {
        await repo.BorrarAsync(id);
        if (borrados is not null) await borrados.AnotarAsync(TipoBorrado.Nota, id);
        Cambio?.Invoke();
    }

    /// <summary>Deshacer un borrado: la vuelve a guardar tal cual.</summary>
    public async Task RestaurarAsync(Nota copia)
    {
        if (borrados is not null) await borrados.QuitarAsync(copia.Id);
        await GuardarMarcadoAsync(copia);
        Cambio?.Invoke();
    }

    /// <summary>Tilda o destilda un ítem desde la tarjeta. Como fijar, no cuenta como edición (no reordena).</summary>
    public async Task AlternarTildeAsync(Guid id, int linea)
    {
        if (await repo.ObtenerAsync(id) is not { Formato: { } formato } n) return;
        var nuevo = DocumentoNota.AlternarTilde(formato, linea);
        if (nuevo == formato) return;
        n.Formato = nuevo;
        await GuardarMarcadoAsync(n);
        Cambio?.Invoke();
    }

    /// <summary>Fijar y el color no cuentan como edición: no tocan ActualizadoEn.</summary>
    private async Task ModificarAsync(Guid id, Action<Nota> cambio)
    {
        if (await repo.ObtenerAsync(id) is not { } n) return;
        cambio(n);
        await GuardarMarcadoAsync(n);
        Cambio?.Invoke();
    }

    // Todo guardado deja la marca para juntar con Drive (también fijar, el color y tildar).
    private Task GuardarMarcadoAsync(Nota n)
    {
        n.ModificadoEn = tiempo.GetUtcNow().UtcDateTime;
        return repo.GuardarAsync(n);
    }
}
