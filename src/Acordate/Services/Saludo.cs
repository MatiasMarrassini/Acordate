namespace Acordate.Services;

/// <summary>Textos del encabezado del Inicio. No depende de la cultura del navegador.</summary>
public static class Saludo
{
    private static readonly string[] Dias =
        ["Domingo", "Lunes", "Martes", "Miércoles", "Jueves", "Viernes", "Sábado"];

    private static readonly string[] Meses =
        ["enero", "febrero", "marzo", "abril", "mayo", "junio",
         "julio", "agosto", "septiembre", "octubre", "noviembre", "diciembre"];

    /// <summary>El primer nombre de un nombre completo («Matías Ezequiel Marrassini» → «Matías»); vacío → null.</summary>
    public static string? PrimerNombre(string? completo) =>
        completo?.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault();

    /// <summary>05:00–12:59 "Buen día", 13:00–19:59 "Buenas tardes", el resto "Buenas noches".</summary>
    public static string Para(TimeOnly hora, string nombre)
    {
        var saludo = hora.Hour switch
        {
            >= 5 and < 13 => "Buen día",
            >= 13 and < 20 => "Buenas tardes",
            _ => "Buenas noches",
        };
        return string.IsNullOrWhiteSpace(nombre) ? saludo : $"{saludo}, {nombre.Trim()}";
    }

    public static string FechaLarga(DateOnly fecha) =>
        $"{Dias[(int)fecha.DayOfWeek]} {fecha.Day} de {Meses[fecha.Month - 1]}";
}
