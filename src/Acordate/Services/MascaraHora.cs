namespace Acordate.Services;

/// <summary>
/// Lee una hora escrita a mano: los «:» son opcionales. «2359» → 23:59, «930» → 09:30, «9» → 09:00, «7:5» → 07:05.
/// Vacío es válido (sin hora).
/// </summary>
public static class MascaraHora
{
    public static bool Interpretar(string? texto, out TimeOnly? hora)
    {
        hora = null;
        var t = (texto ?? "").Trim();
        if (t.Length == 0) return true;
        if (t.Any(c => !char.IsAsciiDigit(c) && c != ':')) return false;

        string h, m;
        var partes = t.Split(':');
        if (partes.Length > 2) return false;
        if (partes.Length == 2)
        {
            (h, m) = (partes[0], partes[1]);
            if (h.Length is 0 or > 2 || m.Length is 0 or > 2) return false;
        }
        else
        {
            (h, m) = t.Length switch
            {
                <= 2 => (t, "0"),
                3 => (t[..1], t[1..]),
                4 => (t[..2], t[2..]),
                _ => ("", ""),
            };
            if (h.Length == 0) return false;
        }

        var horas = int.Parse(h);
        var minutos = int.Parse(m);
        if (horas > 23 || minutos > 59) return false;
        hora = new TimeOnly(horas, minutos);
        return true;
    }
}
