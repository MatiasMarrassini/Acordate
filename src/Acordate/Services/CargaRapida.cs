using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Acordate.Models;

namespace Acordate.Services;

/// <summary>Lo que se entendió de un texto de carga rápida (diseño de la tanda A, §1).</summary>
public sealed record CargaRapida(string Titulo, TipoRecordatorio Tipo, DateOnly? Fecha, TimeOnly? Hora, Repeticion? Repeticion, Importancia? Importancia)
{
    /// <summary>El texto nombró un día (hoy, mañana, el viernes, el 15, 20/12…), no solo una hora.</summary>
    public bool DiaExplicito { get; init; }
    /// <summary>Los «#tags» escritos, como se escribieron (sin el #, sin repetir).</summary>
    public IReadOnlyList<string> Etiquetas { get; init; } = Array.Empty<string>();
    /// <summary>El fin de un rango («de 18 a 20»): la hora «Hasta». Null si no se escribió un rango.</summary>
    public TimeOnly? HoraFin { get; init; }
}

/// <summary>
/// Interpreta frases como «mañana 9 pagar la tarjeta» sin IA. Lo que no reconoce queda en el título: nunca adivina.
/// Trabaja sobre una copia en minúsculas y sin tildes con las mismas posiciones que el texto original,
/// así lo que se reconoce en la copia se saca del original.
/// </summary>
public static partial class InterpreteRapido
{
    private const string Dia = "lunes|martes|miercoles|jueves|viernes|sabados?|domingos?";
    private const string Mes = "enero|febrero|marzo|abril|mayo|junio|julio|agosto|septiembre|setiembre|octubre|noviembre|diciembre";

    public static CargaRapida Interpretar(string texto, DateOnly hoy, TimeOnly? ahora = null)
    {
        var original = texto ?? "";
        var t = new Trabajo(original);

        // Primero los tags: «#viernes» es un tag, no una fecha.
        var etiquetas = Etiquetas(t);
        var repeticion = Repeticion(t, out var finRepeticion);
        var importancia = t.Quitar(Urgente()) is not null ? Importancia.Urgente
            : t.Quitar(Importante()) is not null ? Importancia.Alta
            : (Importancia?)null;
        var fecha = Fecha(t, hoy, out var finFecha);
        var diaExplicito = fecha is not null;
        var hora = Hora(t, finFecha ?? finRepeticion, out var horaFin);

        // Una rutina siempre lleva hora: sin una escrita, a las 9 (la vista previa lo muestra).
        if (repeticion is not null && hora is null) hora = new TimeOnly(9, 0);

        // Una hora sin día es para hoy, o para mañana si esa hora ya pasó: si no, el recordatorio nunca avisaría.
        if (fecha is null && repeticion is null && hora is { } h)
            fecha = ahora is { } ya && h < ya ? hoy.AddDays(1) : hoy;

        var tipo = repeticion is not null ? TipoRecordatorio.Rutina
            : fecha is not null || importancia >= Importancia.Alta ? TipoRecordatorio.Importante
            : TipoRecordatorio.General;

        return new CargaRapida(t.Titulo(), tipo, fecha, hora, repeticion, importancia) { DiaExplicito = diaExplicito, Etiquetas = etiquetas.Count > 0 ? etiquetas : Array.Empty<string>(), HoraFin = horaFin };
    }

    // ---- Tags ----

    /// <summary>«#palabra» después de un espacio (o al principio), con al menos una letra: «C#», «a#b» y «#2» no son tags.</summary>
    private static List<string> Etiquetas(Trabajo t)
    {
        var etiquetas = new List<string>();
        var vistas = new HashSet<string>();
        while (t.Buscar(Etiqueta()) is { } m)
        {
            var palabra = m.Groups[1];
            if (vistas.Add(palabra.Value)) etiquetas.Add(t.Original(palabra.Index, palabra.Length));
            t.Quitar(m);
        }
        return etiquetas;
    }

    [GeneratedRegex(@"(?<=^|\s)#([\p{L}\p{N}_-]*\p{L}[\p{L}\p{N}_-]*)(?=\s|$)")]
    private static partial Regex Etiqueta();

    // ---- Repetición ----

    private static Repeticion? Repeticion(Trabajo t, out int? fin)
    {
        fin = null;
        if (t.Quitar(Diaria()) is { } d) { fin = d.Index + d.Length; return new Repeticion(FrecuenciaRepeticion.Diaria); }

        if (t.Quitar(Semanal()) is { } s)
        {
            fin = s.Index + s.Length;
            var dias = DiaNombre().Matches(s.Groups["dias"].Value).Select(m => DiaDeLaSemana(m.Value)).Distinct().ToList();
            return new Repeticion(FrecuenciaRepeticion.Semanal, dias);
        }

        if (t.Quitar(Mensual()) is { } m)
        {
            fin = m.Index + m.Length;
            int? diaDelMes = m.Groups["dia"].Success && int.Parse(m.Groups["dia"].Value) is var n and >= 1 and <= 31 ? n : null;
            return new Repeticion(FrecuenciaRepeticion.Mensual, null, diaDelMes);
        }

        return null;
    }

    // ---- Fecha ----

    private static DateOnly? Fecha(Trabajo t, DateOnly hoy, out int? fin)
    {
        fin = null;

        if (t.Quitar(PasadoManana()) is { } pm) { fin = pm.Index + pm.Length; return hoy.AddDays(2); }
        if (t.Quitar(Manana()) is { } ma) { fin = ma.Index + ma.Length; return hoy.AddDays(1); }
        if (t.Quitar(Hoy()) is { } h) { fin = h.Index + h.Length; return hoy; }

        if (t.Quitar(EnDias()) is { } en)
        {
            fin = en.Index + en.Length;
            var n = int.Parse(en.Groups["n"].Value);
            return hoy.AddDays(en.Groups["unidad"].Value.StartsWith("semana") ? n * 7 : n);
        }

        // Una fecha que no existe («29 de febrero», «31/02») queda en el título y no se busca otra: nunca adivina.
        if (t.Buscar(Barra()) is { } b)
        {
            if (FechaConBarra(b, hoy) is not { } fb) return null;
            t.Quitar(b); fin = b.Index + b.Length; return fb;
        }
        if (t.Buscar(DeMes()) is { } dm)
        {
            if (FechaDeMes(dm, hoy) is not { } fdm) return null;
            t.Quitar(dm); fin = dm.Index + dm.Length; return fdm;
        }

        if (t.Quitar(DiaSuelto()) is { } ds)
        {
            fin = ds.Index + ds.Length;
            var objetivo = DiaDeLaSemana(ds.Groups["dia"].Value);
            var dias = ((int)objetivo - (int)hoy.DayOfWeek + 7) % 7;
            return hoy.AddDays(dias == 0 ? 7 : dias);
        }

        if (t.Buscar(ElNumero()) is { } el && int.Parse(el.Groups["n"].Value) is var d and >= 1 and <= 31)
        {
            t.Quitar(el);
            fin = el.Index + el.Length;
            return ProximoDiaDelMes(d, hoy);
        }

        return null;
    }

    private static DateOnly? FechaConBarra(Match m, DateOnly hoy)
    {
        var dia = int.Parse(m.Groups["d"].Value);
        var mes = int.Parse(m.Groups["m"].Value);
        if (m.Groups["a"].Success)
        {
            var anio = int.Parse(m.Groups["a"].Value);
            if (anio < 100) anio += 2000;
            return Valida(anio, mes, dia);
        }
        return EsteAnioOElQueViene(mes, dia, hoy);
    }

    private static DateOnly? FechaDeMes(Match m, DateOnly hoy)
    {
        var dia = int.Parse(m.Groups["d"].Value);
        var mes = NumeroDeMes(m.Groups["mes"].Value);
        return m.Groups["a"].Success ? Valida(int.Parse(m.Groups["a"].Value), mes, dia) : EsteAnioOElQueViene(mes, dia, hoy);
    }

    private static DateOnly? EsteAnioOElQueViene(int mes, int dia, DateOnly hoy) =>
        Valida(hoy.Year, mes, dia) is { } f && f >= hoy ? f : Valida(hoy.Year + 1, mes, dia);

    private static DateOnly ProximoDiaDelMes(int dia, DateOnly hoy)
    {
        var mes = new DateOnly(hoy.Year, hoy.Month, 1);
        while (true)
        {
            if (dia <= DateTime.DaysInMonth(mes.Year, mes.Month) && new DateOnly(mes.Year, mes.Month, dia) is var f && f >= hoy) return f;
            mes = mes.AddMonths(1);
        }
    }

    private static DateOnly? Valida(int anio, int mes, int dia) =>
        mes is >= 1 and <= 12 && anio is >= 1 and <= 9999 && dia >= 1 && dia <= DateTime.DaysInMonth(anio, mes) ? new DateOnly(anio, mes, dia) : null;

    // ---- Hora ----

    private static bool EsRangoDeHoras(Trabajo t, Match rg, int? despuesDe) =>
        rg.Groups["de"].Success || rg.Groups["min"].Success || rg.Groups["min2"].Success || rg.Groups["hs"].Success || rg.Groups["hs2"].Success
        || despuesDe is { } d && d <= rg.Index && string.IsNullOrWhiteSpace(t.Original(d, rg.Index - d));

    private static TimeOnly? Hora(Trabajo t, int? despuesDe, out TimeOnly? horaFin)
    {
        horaFin = null;
        Match? m = null;
        if (t.Buscar(Mediodia()) is { } md) { t.Quitar(md); return new TimeOnly(12, 0); }

        // «de 18 a 20», «18 a 20hs», «de 9:30 a 11»: Desde y Hasta. Un fin que no es posterior no es rango.
        // Sin «de», «hs», minutos ni un día justo antes, «capítulos 3 a 5» o «páginas 10 a 20» no son horas.
        if (t.Buscar(Rango()) is { } rg && EsRangoDeHoras(t, rg, despuesDe) && HoraValida(rg) is { } desde
            && HoraValida(int.Parse(rg.Groups["h2"].Value), rg.Groups["min2"].Success ? int.Parse(rg.Groups["min2"].Value) : 0) is { } hasta
            && hasta > desde)
        {
            t.Quitar(rg);
            horaFin = hasta;
            return desde;
        }

        // «8 pm», «8pm», «8:30 p. m.», «9 am».
        if (t.Buscar(AmPm()) is { } ap && int.Parse(ap.Groups["h"].Value) is var h12 and >= 1 and <= 12
            && (ap.Groups["min"].Success ? int.Parse(ap.Groups["min"].Value) : 0) is var mi and >= 0 and <= 59)
        {
            t.Quitar(ap);
            var pm = ap.Groups["ap"].Value == "p";
            return new TimeOnly(pm ? (h12 % 12) + 12 : h12 % 12, mi);
        }

        foreach (var regex in new[] { ALas(), HoraConMinutos(), HoraConH() })
            if (t.Buscar(regex) is { } candidata && HoraValida(candidata) is not null) { m = candidata; break; }

        if (m is null && despuesDe is { } inicio && t.BuscarDesde(NumeroInicial(), inicio) is { } suelto && HoraValida(suelto) is not null)
            m = suelto;

        if (m is null || HoraValida(m) is not { } hora)
        {
            // Sin hora escrita, «el lunes a la mañana» da una hora típica. Sin un día («llamar a la mañana»), no adivina.
            if (despuesDe is not null && t.Quitar(PeriodoSuelto()) is { } ps)
                return ps.Groups["p"].Value switch { "manana" => new TimeOnly(9, 0), "tarde" => new TimeOnly(16, 0), _ => new TimeOnly(20, 0) };
            return null;
        }
        t.Quitar(m);
        var fin = m.Index + m.Length;

        // «9 y media», «9 y cuarto», «9 y 30», «9 menos cuarto».
        if (hora.Minute == 0 && t.BuscarDesde(Fraccion(), fin) is { } f)
        {
            var minutos = f.Groups["menos"].Success ? -15
                : f.Groups["frac"].Value == "media" ? 30
                : f.Groups["frac"].Value == "cuarto" ? 15
                : int.Parse(f.Groups["frac"].Value);
            if (minutos is >= -15 and <= 59)
            {
                t.Quitar(f);
                hora = hora.AddMinutes(minutos);
                fin = f.Index + f.Length;
            }
        }

        if (t.BuscarDesde(Periodo(), fin) is { } p)
        {
            t.Quitar(p);
            if (p.Groups["p"].Value == "noche" && hora.Hour == 12) hora = new TimeOnly(0, hora.Minute); // «12 de la noche» es medianoche
            else if (p.Groups["p"].Value is "tarde" or "noche" && hora.Hour < 12) hora = hora.AddHours(12);
        }
        return hora;
    }

    private static TimeOnly? HoraValida(Match m) =>
        HoraValida(int.Parse(m.Groups["h"].Value), m.Groups["min"].Success ? int.Parse(m.Groups["min"].Value) : 0);

    private static TimeOnly? HoraValida(int h, int min) =>
        h is >= 0 and <= 23 && min is >= 0 and <= 59 ? new TimeOnly(h, min) : null;

    // ---- Auxiliares ----

    private static DayOfWeek DiaDeLaSemana(string nombre) => nombre.TrimEnd('s') switch
    {
        "lune" or "lunes" => DayOfWeek.Monday,
        "marte" or "martes" => DayOfWeek.Tuesday,
        "miercole" or "miercoles" => DayOfWeek.Wednesday,
        "jueve" or "jueves" => DayOfWeek.Thursday,
        "vierne" or "viernes" => DayOfWeek.Friday,
        "sabado" => DayOfWeek.Saturday,
        _ => DayOfWeek.Sunday,
    };

    private static int NumeroDeMes(string nombre) => nombre switch
    {
        "enero" => 1, "febrero" => 2, "marzo" => 3, "abril" => 4, "mayo" => 5, "junio" => 6, "julio" => 7,
        "agosto" => 8, "septiembre" or "setiembre" => 9, "octubre" => 10, "noviembre" => 11, _ => 12,
    };

    [GeneratedRegex(@"\b(todos los dias|cada dia|diariamente)\b")] private static partial Regex Diaria();
    [GeneratedRegex(@"\b(?:todos los|cada|los)\s+(?<dias>(?:" + Dia + @")(?:\s*(?:,|\by\b)\s*(?:los\s+)?(?:" + Dia + @"))*)\b")] private static partial Regex Semanal();
    [GeneratedRegex(@"\b(?:todos los meses|cada mes|mensualmente)\b(?:\s+el\s+(?<dia>\d{1,2})\b)?")] private static partial Regex Mensual();
    [GeneratedRegex(Dia)] private static partial Regex DiaNombre();
    [GeneratedRegex(@"\burgente\b")] private static partial Regex Urgente();
    [GeneratedRegex(@"\bimportante\b")] private static partial Regex Importante();
    [GeneratedRegex(@"\bpasado manana\b")] private static partial Regex PasadoManana();
    [GeneratedRegex(@"(?<!\b(?:la|al)\s)\bmanana\b")] private static partial Regex Manana();
    [GeneratedRegex(@"\bhoy\b")] private static partial Regex Hoy();
    [GeneratedRegex(@"\ben\s+(?<n>\d{1,3})\s+(?<unidad>dias?|semanas?)\b")] private static partial Regex EnDias();
    [GeneratedRegex(@"\b(?<d>\d{1,2})/(?<m>\d{1,2})(?:/(?<a>\d{2}|\d{4}))?\b")] private static partial Regex Barra();
    [GeneratedRegex(@"\b(?<d>\d{1,2})\s+de\s+(?<mes>" + Mes + @")(?:\s+(?:de\s+)?(?<a>\d{4}))?\b")] private static partial Regex DeMes();
    [GeneratedRegex(@"\b(?:(?:el\s+)?(?:este|proximo)\s+|el\s+)?(?<dia>lunes|martes|miercoles|jueves|viernes|sabado|domingo)\b")] private static partial Regex DiaSuelto();
    [GeneratedRegex(@"\bel\s+(?<n>\d{1,2})\b(?![:./%,\d])")] private static partial Regex ElNumero();
    [GeneratedRegex(@"\b(?:al\s+|del\s+|a\s+)?mediodia\b")] private static partial Regex Mediodia();
    // Los montos («12.000», «$1.200,50») no son horas: ni un dígito, punto, coma o $ antes, ni otro dígito después.
    // «a las 2 primas» es una cantidad; «a las 9 vamos», «9 los chicos» o «7 dos turnos» no.
    private const string NoCantidad = @"(?!\s+(?!(?:horas|menos|los|las|nos|vos|unos|unas|dos|tres|todos|todas|ambos|vamos|vemos)\b)[a-z]+(?:as|os)\b)";
    [GeneratedRegex(@"\ba\s+las?\s+(?<h>\d{1,2})(?:[:.](?<min>\d{2})(?!\d))?(?:\s*(?:hs|h)\b)?(?![/\d]|[.,]\d)" + NoCantidad)] private static partial Regex ALas();
    [GeneratedRegex(@"(?<![\d.,$])\b(?<h>\d{1,2})[:.](?<min>\d{2})(?![\d]|[.,]\d)(?:\s*(?:hs|h)\b)?")] private static partial Regex HoraConMinutos();
    [GeneratedRegex(@"(?<![\d.,$])\b(?<h>\d{1,2})\s*(?:hs|h)\b")] private static partial Regex HoraConH();
    [GeneratedRegex(@"\G\s+(?<h>\d{1,2})(?:[:.](?<min>\d{2})(?!\d))?(?:\s*(?:hs|h)\b)?\b(?![:./,\d%])" + NoCantidad)] private static partial Regex NumeroInicial();
    [GeneratedRegex(@"(?<![\d.,$/])\b(?<de>(?:de|desde)\s+)?(?:las\s+)?(?<h>\d{1,2})(?:[:.](?<min>\d{2}))?(?<hs>\s*(?:hs|h)\b)?\s+(?:a|hasta)\s+(?:las\s+)?(?<h2>\d{1,2})(?:[:.](?<min2>\d{2}))?(?<hs2>\s*(?:hs|h)\b)?(?![/\d]|[.,]\d)" + NoCantidad)] private static partial Regex Rango();
    [GeneratedRegex(@"(?:\ba\s+las?\s+)?(?<![\d.,$/])\b(?<h>\d{1,2})(?:[:.](?<min>\d{2}))?\s*(?<ap>[ap])\.?\s?m\.?(?![a-z])")] private static partial Regex AmPm();
    [GeneratedRegex(@"\b(?:a|por|de)\s+la\s+(?<p>manana|tarde|noche)\b")] private static partial Regex PeriodoSuelto();
    [GeneratedRegex(@"\G\s+(?:y\s+(?<frac>media|cuarto|\d{1,2})|(?<menos>menos\s+cuarto))\b")] private static partial Regex Fraccion();
    [GeneratedRegex(@"\G\s*(?:de|a)\s+la\s+(?<p>manana|tarde|noche|madrugada)\b")] private static partial Regex Periodo();

    /// <summary>El texto original y su copia normalizada; lo reconocido se borra de la copia y se marca para sacarlo del título.</summary>
    private sealed class Trabajo
    {
        private readonly string _original;
        private readonly char[] _normal;
        private readonly bool[] _quitado;

        public Trabajo(string original)
        {
            _original = original;
            _normal = original.Select(Normalizar).ToArray();
            _quitado = new bool[original.Length];
        }

        private string Normal => new(_normal);

        public string Original(int inicio, int largo) => _original.Substring(inicio, largo);

        public Match? Buscar(Regex r) => r.Match(Normal) is { Success: true } m ? m : null;

        public Match? BuscarDesde(Regex r, int inicio) =>
            inicio <= _normal.Length && r.Match(Normal, inicio) is { Success: true } m ? m : null;

        public Match? Quitar(Regex r) => Buscar(r) is { } m ? Quitar(m) : null;

        public Match Quitar(Match m)
        {
            for (var i = m.Index; i < m.Index + m.Length; i++)
            {
                _normal[i] = ' ';
                _quitado[i] = true;
            }
            return m;
        }

        public string Titulo()
        {
            var quitado = (bool[])_quitado.Clone();
            var palabras = new List<(int Inicio, int Fin)>();
            for (var i = 0; i < _original.Length;)
            {
                if (quitado[i] || char.IsWhiteSpace(_original[i])) { i++; continue; }
                var inicio = i;
                while (i < _original.Length && !quitado[i] && !char.IsWhiteSpace(_original[i])) i++;
                palabras.Add((inicio, i));
            }

            // Lo que queda colgando al sacar la fecha o la hora: «,», «:» o «-» sueltos, siempre; «el», «a», «para»…,
            // solo si tocan algo que se sacó (así «La Plata viaje» no pierde el «La»).
            bool Colgado((int Inicio, int Fin) p)
            {
                var texto = _original[p.Inicio..p.Fin];
                if (texto.Trim(',', ';', '-', ':', '.').Length == 0) return true;
                if (Normalizado(texto) is not ("a" or "el" or "la" or "para" or "de" or "y" or "al")) return false;
                return Toca(p.Inicio - 1, -1) || Toca(p.Fin, 1);
            }
            bool Toca(int i, int paso)
            {
                while (i >= 0 && i < _original.Length && !quitado[i] && char.IsWhiteSpace(_original[i])) i += paso;
                return i >= 0 && i < _original.Length && quitado[i];
            }
            void Sacar((int Inicio, int Fin) p)
            {
                for (var k = p.Inicio; k < p.Fin; k++) quitado[k] = true;
                palabras.Remove(p);
            }
            while (palabras.Count > 0 && Colgado(palabras[0])) Sacar(palabras[0]);
            while (palabras.Count > 0 && Colgado(palabras[^1])) Sacar(palabras[^1]);

            var titulo = string.Join(' ', palabras.Select(p => _original[p.Inicio..p.Fin]));
            return titulo.Length == 0 ? "" : char.ToUpper(titulo[0], CultureInfo.CurrentCulture) + titulo[1..];
        }

        private static string Normalizado(string s) => new(s.Select(Normalizar).ToArray());

        private static char Normalizar(char c)
        {
            // Las mitades de un emoji (pares sustitutos) no se pueden normalizar solas: quedan como están.
            if (char.IsSurrogate(c)) return c;
            try { return char.ToLowerInvariant(c.ToString().Normalize(NormalizationForm.FormD)[0]); }
            catch (ArgumentException) { return c; }
        }
    }
}
