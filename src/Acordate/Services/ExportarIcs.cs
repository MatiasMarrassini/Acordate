using System.Text;
using Acordate.Models;
using Acordate.Services.Google;

namespace Acordate.Services;

/// <summary>
/// Los recordatorios con fecha en un archivo .ics (RFC 5545) para importar en otro calendario (tanda E4, punto 25).
/// Van los activos sin finalizar; las rutinas con su RRULE. Los eventos traídos de Google no. Las horas van como
/// hora local sin zona («flotante»): el otro calendario las toma en su propia zona.
/// </summary>
public static class ExportarIcs
{
    public static string Generar(IEnumerable<Recordatorio> todos, DateTime ahoraUtc)
    {
        var sb = new StringBuilder();
        Linea(sb, "BEGIN:VCALENDAR");
        Linea(sb, "VERSION:2.0");
        Linea(sb, "PRODID:-//Acordate//Acordate//ES");
        Linea(sb, "CALSCALE:GREGORIAN");
        var sello = ahoraUtc.ToUniversalTime().ToString("yyyyMMdd'T'HHmmss'Z'");
        foreach (var r in todos.Where(r => !r.Archivado && r.Estado != EstadoTablero.Finalizado).OrderBy(r => r.Fecha))
            Evento(sb, r, sello);
        Linea(sb, "END:VCALENDAR");
        return sb.ToString();
    }

    private static void Evento(StringBuilder sb, Recordatorio r, string sello)
    {
        var rrule = MapeoRecordatorio.Rrule(r);
        DateOnly inicio;
        if (rrule is not null)
        {
            // Una serie empieza en su primera ocurrencia real, como en Google.
            var desde = r.Fecha ?? DateOnly.FromDateTime(r.CreadoEn);
            if (Recurrencia.ProximaOcurrencia(r, desde) is not { } primera) return;
            inicio = primera;
        }
        else if (r.Fecha is { } f) inicio = f;
        else return;

        Linea(sb, "BEGIN:VEVENT");
        Linea(sb, $"UID:{r.Id}@acordate");
        Linea(sb, $"DTSTAMP:{sello}");
        Linea(sb, "SUMMARY:" + Escapar(r.Titulo));
        if (!string.IsNullOrWhiteSpace(r.Descripcion)) Linea(sb, "DESCRIPTION:" + Escapar(r.Descripcion));
        if (r.Hora is { } hora)
        {
            var comienzo = inicio.ToDateTime(hora);
            var fin = r.HoraFin is { } hf && hf > hora ? inicio.ToDateTime(hf) : comienzo + MapeoRecordatorio.DuracionConHora;
            Linea(sb, "DTSTART:" + comienzo.ToString("yyyyMMdd'T'HHmmss"));
            Linea(sb, "DTEND:" + fin.ToString("yyyyMMdd'T'HHmmss"));
        }
        else
        {
            // Todo el día: el fin es exclusivo, el día después del último.
            var ultimo = rrule is null && Recurrencia.UltimoDia(r) is { } u ? u : inicio;
            Linea(sb, "DTSTART;VALUE=DATE:" + inicio.ToString("yyyyMMdd"));
            Linea(sb, "DTEND;VALUE=DATE:" + ultimo.AddDays(1).ToString("yyyyMMdd"));
        }
        if (rrule is not null) Linea(sb, rrule);
        Linea(sb, "END:VEVENT");
    }

    private static string Escapar(string texto) => texto
        .Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,")
        .Replace("\r\n", "\\n").Replace("\n", "\\n").Replace("\r", "\\n");

    /// <summary>Cada línea termina en CRLF y se pliega a 75 bytes (UTF-8) sin partir un carácter.</summary>
    private static void Linea(StringBuilder sb, string linea)
    {
        var bytes = 0;
        var limite = 75;
        foreach (var ch in EnumerarTexto(linea))
        {
            var n = Encoding.UTF8.GetByteCount(ch);
            if (bytes + n > limite)
            {
                sb.Append("\r\n ");
                bytes = 1;
            }
            sb.Append(ch);
            bytes += n;
        }
        sb.Append("\r\n");
    }

    private static IEnumerable<string> EnumerarTexto(string s)
    {
        var e = System.Globalization.StringInfo.GetTextElementEnumerator(s);
        while (e.MoveNext()) yield return (string)e.Current;
    }
}
