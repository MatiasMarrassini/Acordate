using Acordate.Models;

namespace Acordate.Services;

/// <summary>Calcula qué avisos tocan en una ventana de tiempo (diseño §8.4).</summary>
public static class CalculadorAvisos
{
    public static TimeSpan Anticipacion(AvisoAnticipado aviso) => aviso switch
    {
        AvisoAnticipado.Minutos5 => TimeSpan.FromMinutes(5),
        AvisoAnticipado.Minutos15 => TimeSpan.FromMinutes(15),
        AvisoAnticipado.Hora1 => TimeSpan.FromHours(1),
        AvisoAnticipado.Dia1 => TimeSpan.FromDays(1),
        _ => TimeSpan.Zero,
    };

    /// <summary>Avisos con momento en (<paramref name="desdeExclusivo"/>, <paramref name="hastaInclusivo"/>] que todavía no se avisaron.</summary>
    public static IReadOnlyList<Aviso> Calcular(
        IEnumerable<Recordatorio> todos,
        DateTime desdeExclusivo,
        DateTime hastaInclusivo,
        Configuracion cfg,
        IReadOnlySet<string> yaAvisados)
    {
        var hoy = DateOnly.FromDateTime(hastaInclusivo);
        var primerDia = DateOnly.FromDateTime(desdeExclusivo);
        // Un aviso con un día de anticipación cae el día anterior a su ocurrencia.
        var ultimoDia = DateOnly.FromDateTime(hastaInclusivo).AddDays(1);

        var avisos = new List<Aviso>();
        foreach (var r in todos.Where(PuedeAvisar))
        {
            for (var dia = primerDia; dia <= ultimoDia; dia = dia.AddDays(1))
            {
                if (!Recurrencia.OcurreEn(r, dia)) continue;
                // Uno de varios días avisa solo el primero.
                if (r.Repeticion is null && dia != r.Fecha) continue;
                if (r.Tipo == TipoRecordatorio.Rutina && r.DiasCompletados.Contains(dia)) continue;

                var momento = dia.ToDateTime(r.Hora ?? cfg.HoraAvisoTodoElDia) - Anticipacion(r.AvisoAnticipado);
                if (momento <= desdeExclusivo || momento > hastaInclusivo) continue;

                var aviso = new Aviso(r.Id, dia, momento, r.Titulo, Detalle(cfg, r, dia, hoy), r.Importancia);
                if (!yaAvisados.Contains(aviso.Clave)) avisos.Add(aviso);
            }
        }

        return avisos.OrderBy(a => a.Momento).ToList();
    }

    /// <summary>Los eventos de Google avisan 10 minutos antes (opción de Configuración → Notificaciones).</summary>
    public static readonly TimeSpan AnticipacionExternos = TimeSpan.FromMinutes(10);

    /// <summary>Avisos de eventos de Google con hora en (<paramref name="desdeExclusivo"/>, <paramref name="hastaInclusivo"/>]. Los de todo el día no avisan.</summary>
    public static IReadOnlyList<Aviso> CalcularExternos(
        IEnumerable<EventoExterno> eventos,
        DateTime desdeExclusivo,
        DateTime hastaInclusivo,
        IReadOnlySet<string> yaAvisados,
        bool doce = false)
    {
        var hoy = DateOnly.FromDateTime(hastaInclusivo);
        return eventos
            .Where(e => !e.TodoElDia)
            .Select(e => new Aviso(e.Id, e.PrimerDia, e.Inicio - AnticipacionExternos, e.Titulo,
                PresentacionRecordatorio.TextoFecha(e.PrimerDia, TimeOnly.FromDateTime(e.Inicio), hoy, doce: doce), Importancia.Media) { Externo = true })
            .Where(a => a.Momento > desdeExclusivo && a.Momento <= hastaInclusivo && !yaAvisados.Contains(a.Clave))
            .OrderBy(a => a.Momento)
            .ToList();
    }

    private static bool PuedeAvisar(Recordatorio r) =>
        r.Notificar
        && !r.Archivado
        && (r.Tipo == TipoRecordatorio.Rutina || r.Estado != EstadoTablero.Finalizado);

    private static string Detalle(Configuracion cfg, Recordatorio r, DateOnly ocurrencia, DateOnly hoy) =>
        r.Hora is null && ocurrencia == hoy
            ? "Hoy · todo el día"
            : PresentacionRecordatorio.TextoFecha(ocurrencia, r.Hora, hoy, doce: !cfg.Formato24h);
}
