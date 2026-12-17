using Acordate.Models;
using Acordate.Storage;

namespace Acordate.Services;

/// <summary>
/// El «To do de hoy»: renglones del día guardados en este dispositivo. Al cambiar de día lo que quedó pasa a
/// pendientes hasta que el usuario elija pasarlo a hoy, mandarlo a Notas o descartarlo.
/// </summary>
public sealed class TodoHoyService(IAlmacenTodo almacen, ICanalTodo canal, NotasService notas, TimeProvider tiempo)
{
    private bool _iniciado;
    // Cuántas veces se guardó: una recarga que empezó antes de un guardado no lo pisa con lo viejo.
    private int _guardados;

    public EstadoTodo Estado { get; private set; } = new();
    /// <summary>Ya se leyó lo guardado (antes de eso, <see cref="Estado"/> está vacío).</summary>
    public bool Cargado { get; private set; }
    public event Action? Cambio;

    private DateOnly Hoy => DateOnly.FromDateTime(tiempo.GetLocalNow().DateTime);
    private DiaTodo Actual => Estado.Actual ??= new DiaTodo { Fecha = Hoy };

    public async Task IniciarAsync()
    {
        await CargarAsync();
        Cambio?.Invoke();
        if (_iniciado) return;
        _iniciado = true;
        await canal.EscucharAsync(async () => { await CargarAsync(); Cambio?.Invoke(); });
    }

    private async Task CargarAsync()
    {
        var antes = _guardados;
        var leido = await almacen.CargarAsync();
        if (Cargado && _guardados != antes) return;
        Estado = leido ?? new EstadoTodo();
        if (TodoHoy.AlAbrir(Estado, Hoy)) await almacen.GuardarAsync(Estado);
        Cargado = true;
    }

    /// <summary>Por si la app quedó abierta pasada la medianoche.</summary>
    public async Task RevisarDiaAsync()
    {
        if (Cargado && TodoHoy.AlAbrir(Estado, Hoy)) await GuardarAsync();
    }

    public Task AgregarAsync(string texto, bool esTarea)
    {
        texto = texto.Trim();
        if (texto.Length == 0) return Task.CompletedTask;
        Actual.Renglones.Add(new RenglonTodo { Texto = texto, EsTarea = esTarea });
        Estado.UltimoEsTarea = esTarea;
        return GuardarAsync();
    }

    public Task AlternarAsync(Guid id) => Cambiar(id, r => { if (r.EsTarea) r.Hecho = !r.Hecho; });

    public Task CambiarTipoAsync(Guid id) => Cambiar(id, r => { r.EsTarea = !r.EsTarea; r.Hecho = false; });

    public Task EditarAsync(Guid id, string texto)
    {
        texto = texto.Trim();
        return texto.Length == 0 ? BorrarAsync(id) : Cambiar(id, r => r.Texto = texto);
    }

    public Task BorrarAsync(Guid id) => Actual.Renglones.RemoveAll(r => r.Id == id) > 0 ? GuardarAsync() : Task.CompletedTask;

    /// <summary>Crea la nota «To do dd/MM/yyyy» con el To do de hoy y lo vacía. Null si estaba vacío.</summary>
    public async Task<Guid?> MandarANotasAsync()
    {
        if (Actual.Renglones.Count == 0) return null;
        var id = await CrearNotaAsync(Actual);
        Actual.Renglones.Clear();
        await GuardarAsync();
        return id;
    }

    public async Task MandarPendientesANotasAsync()
    {
        foreach (var d in Estado.Pendientes) await CrearNotaAsync(d);
        Estado.Pendientes.Clear();
        await GuardarAsync();
    }

    public Task PasarPendientesAHoyAsync()
    {
        _ = Actual;
        TodoHoy.PasarAHoy(Estado);
        return GuardarAsync();
    }

    /// <summary>Descarta lo pendiente y lo devuelve, para «Deshacer».</summary>
    public async Task<IReadOnlyList<DiaTodo>> DescartarPendientesAsync()
    {
        var descartados = Estado.Pendientes.ToList();
        Estado.Pendientes.Clear();
        await GuardarAsync();
        return descartados;
    }

    public Task RestaurarPendientesAsync(IReadOnlyList<DiaTodo> dias)
    {
        Estado.Pendientes.AddRange(dias);
        Estado.Pendientes = Estado.Pendientes.OrderBy(d => d.Fecha).ToList();
        return GuardarAsync();
    }

    /// <summary>Para «Borrar todos los datos».</summary>
    public async Task BorrarTodoAsync()
    {
        await almacen.BorrarAsync();
        Estado = new EstadoTodo { Actual = new DiaTodo { Fecha = Hoy } };
        await canal.AvisarAsync();
        Cambio?.Invoke();
    }

    private async Task<Guid> CrearNotaAsync(DiaTodo d)
    {
        var nota = notas.Nueva();
        nota.Titulo = TodoHoy.TituloNota(d.Fecha);
        nota.Formato = TodoHoy.Documento(d);
        nota.Cuerpo = DocumentoNota.TextoPlano(nota.Formato);
        await notas.GuardarAsync(nota);
        return nota.Id;
    }

    private Task Cambiar(Guid id, Action<RenglonTodo> cambio)
    {
        if (Actual.Renglones.FirstOrDefault(r => r.Id == id) is not { } r) return Task.CompletedTask;
        cambio(r);
        return GuardarAsync();
    }

    private async Task GuardarAsync()
    {
        // Antes de leer lo guardado no se guarda nada: pisaría el To do y los días pendientes.
        if (!Cargado) return;
        _guardados++;
        await almacen.GuardarAsync(Estado);
        await canal.AvisarAsync();
        Cambio?.Invoke();
    }
}
