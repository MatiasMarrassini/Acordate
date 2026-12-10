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

    public async Task ChequearAsync()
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
        var avisos = CalculadorAvisos.Calcular(await repo.ObtenerTodosAsync(), desde, ahora, cfg.Actual, estado.Avisados);
        if (google is not null && cfg.Actual.AvisarEventosGoogle)
            avisos = [.. avisos.Concat(CalculadorAvisos.CalcularExternos(await google.EventosAsync(), desde, ahora, estado.Avisados)).OrderBy(a => a.Momento)];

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

    private async Task NotificarAsync(IReadOnlyList<Aviso> avisos, DateTime ahora)
    {
        if (await notificador.PermisoAsync() != PermisoNotificaciones.Concedido) return;

        var atrasados = avisos.Where(a => a.Momento < ahora - MargenAtrasado).ToList();
        foreach (var a in avisos.Except(atrasados))
            await notificador.MostrarAsync(
                a.Externo ? $"📅 Acordate: {a.Titulo}" : $"{PresentacionRecordatorio.Marca(a.Importancia)} Acordate: {a.Titulo}",
                a.Detalle, a.Clave, a.Externo ? null : a.RecordatorioId);

        if (atrasados.Count > 0)
            await notificador.MostrarAsync(
                $"Acordate: te perdiste {atrasados.Count} {(atrasados.Count == 1 ? "aviso" : "avisos")}",
                CuerpoResumen(atrasados), "resumen", null);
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

    public Task ProbarAsync() =>
        notificador.MostrarAsync("Acordate: notificación de prueba", "Si ves esto, los avisos funcionan.", "prueba", null);
}
