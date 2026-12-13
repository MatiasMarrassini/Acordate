using Acordate.Models;
using Acordate.Services.Google;
using Acordate.Storage;

namespace Acordate.Services;

/// <summary>
/// Manda los avisos de los recordatorios (diseño §8.4). Lo que venció mientras la app estaba cerrada
/// se junta en una sola notificación resumen. Todo aviso queda además en <see cref="EnPantalla"/>,
/// así se ve en la app aunque el navegador tenga las notificaciones bloqueadas.
/// </summary>
public sealed class NotificacionesService(
    IRepositorio<Recordatorio> repo,
    ConfiguracionService cfg,
    IAlmacenEstadoAvisos almacen,
    INotificadorNavegador notificador,
    TimeProvider tiempo,
    GoogleCalendarService? google = null)
{
    public static readonly TimeSpan MargenAtrasado = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan MaximoHaciaAtras = TimeSpan.FromDays(7);
    private const int DiasQueSeRecuerdanLosAvisados = 8;
    private const int TitulosEnElResumen = 3;

    private readonly List<Aviso> _enPantalla = [];

    public IReadOnlyList<Aviso> EnPantalla => _enPantalla;

    public event Action? Cambio;

    // ChequearAsync y PosponerAsync leen y guardan el mismo estado: de a uno, para que uno no pise lo que guardó el otro.
    private readonly SemaphoreSlim _estadoOcupado = new(1, 1);

    public async Task ChequearAsync()
    {
        await _estadoOcupado.WaitAsync();
        try { await ChequearSinEsperarAsync(); }
        finally { _estadoOcupado.Release(); }
    }

    private async Task ChequearSinEsperarAsync()
    {
        var ahora = tiempo.GetLocalNow().DateTime;
        var estado = await almacen.CargarAsync();

        // Primera vez: no se avisa nada histórico, solo se marca desde cuándo mirar.
        if (estado.UltimoChequeo is not { } ultimo)
        {
            estado.UltimoChequeo = ahora;
            await almacen.GuardarAsync(estado);
            Cambio?.Invoke();
            return;
        }

        var desde = ultimo > ahora - MaximoHaciaAtras ? ultimo : ahora - MaximoHaciaAtras;
        var todos = await repo.ObtenerTodosAsync();
        var avisos = CalculadorAvisos.Calcular(todos, desde, ahora, cfg.Actual, estado.Avisados);
        if (google is not null && cfg.Actual.AvisarEventosGoogle)
            avisos = [.. avisos.Concat(CalculadorAvisos.CalcularExternos(await google.EventosAsync(), desde, ahora, estado.Avisados, !cfg.Actual.Formato24h)).OrderBy(a => a.Momento)];
        avisos = [.. avisos.Concat(PospuestosVencidos(estado, todos, ahora)).OrderBy(a => a.Momento)];

        if (avisos.Count > 0)
        {
            await NotificarAsync(avisos, ahora);

            foreach (var a in avisos.Where(a => _enPantalla.All(e => e.Clave != a.Clave)))
                _enPantalla.Add(a);
            foreach (var a in avisos) estado.Avisados.Add(a.Clave);
        }

        var limite = DateOnly.FromDateTime(ahora).AddDays(-DiasQueSeRecuerdanLosAvisados);
        estado.Avisados.RemoveWhere(c => FechaDeClave(c) is { } f && f < limite);
        estado.UltimoChequeo = ahora;
        await almacen.GuardarAsync(estado);
        Cambio?.Invoke();
    }

    /// <summary>Saca de la lista los pospuestos que ya vencieron y devuelve los que todavía tienen sentido avisar.</summary>
    private static IEnumerable<Aviso> PospuestosVencidos(EstadoAvisos estado, IReadOnlyList<Recordatorio> todos, DateTime ahora)
    {
        var vencidos = estado.Pospuestos.Where(p => p.Momento <= ahora).ToList();
        estado.Pospuestos.RemoveAll(p => p.Momento <= ahora);

        foreach (var p in vencidos)
        {
            if (!p.Externo && !SigueVigente(todos.FirstOrDefault(r => r.Id == p.RecordatorioId), p.Ocurrencia)) continue;

            var aviso = new Aviso(p.RecordatorioId, p.Ocurrencia, p.Momento, p.Titulo, p.Detalle, p.Importancia)
            {
                Externo = p.Externo,
                PospuestoPara = p.Momento,
            };
            if (!estado.Avisados.Contains(aviso.Clave)) yield return aviso;
        }
    }

    /// <summary>Un pospuesto deja de tener sentido si el recordatorio se borró, se archivó o se finalizó;
    /// en una rutina, si ya se tildó ese día.</summary>
    private static bool SigueVigente(Recordatorio? r, DateOnly ocurrencia) =>
        r is { Archivado: false } && (r.Tipo == TipoRecordatorio.Rutina
            ? !r.DiasCompletados.Contains(ocurrencia)
            : r.Estado != EstadoTablero.Finalizado);

    /// <summary>Saca el aviso del panel y lo vuelve a avisar más tarde. No cambia el recordatorio.</summary>
    public Task PosponerAsync(string clave, Posponer cuanto) =>
        _enPantalla.FirstOrDefault(a => a.Clave == clave) is { } a ? PosponerAsync(a, cuanto) : Task.CompletedTask;

    private async Task PosponerAsync(Aviso a, Posponer cuanto)
    {

        var ahora = tiempo.GetLocalNow().DateTime;
        var momento = cuanto switch
        {
            Posponer.Minutos10 => ahora.AddMinutes(10),
            Posponer.Hora1 => ahora.AddHours(1),
            _ => DateOnly.FromDateTime(ahora).AddDays(1).ToDateTime(cfg.Actual.HoraAvisoTodoElDia),
        };

        await _estadoOcupado.WaitAsync();
        try
        {
            var estado = await almacen.CargarAsync();
            estado.Pospuestos.Add(new Pospuesto(a.RecordatorioId, a.Externo, a.Ocurrencia, momento, a.Titulo, a.Detalle, a.Importancia));
            await almacen.GuardarAsync(estado);
        }
        finally { _estadoOcupado.Release(); }

        _enPantalla.RemoveAll(e => e.Clave == a.Clave);
        Cambio?.Invoke();
    }

    private async Task NotificarAsync(IReadOnlyList<Aviso> avisos, DateTime ahora)
    {
        if (await notificador.PermisoAsync() != PermisoNotificaciones.Concedido) return;

        var atrasados = avisos.Where(a => a.Momento < ahora - MargenAtrasado).ToList();
        foreach (var a in avisos.Except(atrasados))
            await notificador.MostrarAsync(
                a.Externo ? $"📅 Acordate: {a.Titulo}" : $"{PresentacionRecordatorio.Marca(a.Importancia)} Acordate: {a.Titulo}",
                a.Detalle, a.Clave, Destino(a), System.Text.Json.JsonSerializer.Serialize(a));

        if (atrasados.Count > 0)
            await notificador.MostrarAsync(
                $"Acordate: te perdiste {atrasados.Count} {(atrasados.Count == 1 ? "aviso" : "avisos")}",
                CuerpoResumen(atrasados), "resumen", "recordatorios");
    }

    private static string CuerpoResumen(List<Aviso> atrasados)
    {
        var titulos = string.Join(", ", atrasados.Take(TitulosEnElResumen).Select(a => a.Titulo));
        var resto = atrasados.Count - TitulosEnElResumen;
        return resto > 0 ? $"{titulos} y {resto} más" : titulos;
    }

    private static DateOnly? FechaDeClave(string clave) =>
        DateOnly.TryParseExact(clave[(clave.LastIndexOf(':') + 1)..], "yyyy-MM-dd", out var f) ? f : null;

    public void Descartar(string clave)
    {
        if (_enPantalla.RemoveAll(a => a.Clave == clave) > 0) Cambio?.Invoke();
    }

    public void DescartarTodos()
    {
        _enPantalla.Clear();
        Cambio?.Invoke();
    }

    /// <summary>«10 min» o «1 hora» tocados en la notificación de Windows (tanda E3, punto 18).</summary>
    /// Si el aviso ya no está en el panel (se recargó la app o se descartó), se usa lo que trajo la notificación.
    public Task PosponerDesdeNotificacionAsync(string clave, int minutos, string? datos = null)
    {
        Posponer? cuanto = minutos switch { 10 => Posponer.Minutos10, 60 => Posponer.Hora1, _ => null };
        if (cuanto is not { } c) return Task.CompletedTask;
        var aviso = _enPantalla.FirstOrDefault(a => a.Clave == clave) ?? Leer(datos);
        return aviso is not null && aviso.Clave == clave ? PosponerAsync(aviso, c) : Task.CompletedTask;
    }

    private static Aviso? Leer(string? datos)
    {
        if (string.IsNullOrEmpty(datos)) return null;
        try { return System.Text.Json.JsonSerializer.Deserialize<Aviso>(datos); }
        catch (System.Text.Json.JsonException) { return null; }
    }

    public Task EscucharNotificacionesAsync() => notificador.EscucharAccionesAsync(PosponerDesdeNotificacionAsync);

    public Task ProbarAsync() =>
        // Un tag nuevo cada vez: con el mismo, el navegador reemplaza la anterior sin volver a mostrarla.
        notificador.MostrarAsync("Acordate: notificación de prueba", "Si ves esto, los avisos funcionan.", $"prueba-{Guid.NewGuid():N}", "recordatorios");

    /// <summary>Adónde lleva tocar la notificación: el recordatorio, o el Calendario en el día del evento de Google.</summary>
    private static string Destino(Aviso a) =>
        a.Externo ? $"calendario?dia={a.Ocurrencia:yyyy-MM-dd}" : $"recordatorios?abrir={a.RecordatorioId}";

    /// <summary>«Borrar todos los datos»: los pospuestos y lo que hay en pantalla se olvidan.</summary>
    public async Task OlvidarPospuestosAsync()
    {
        await _estadoOcupado.WaitAsync();
        try
        {
            var estado = await almacen.CargarAsync();
            estado.Pospuestos.Clear();
            await almacen.GuardarAsync(estado);
        }
        finally { _estadoOcupado.Release(); }
        _enPantalla.Clear();
        Cambio?.Invoke();
    }
}
