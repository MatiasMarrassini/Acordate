using Acordate.Models;

namespace Acordate.Services;

/// <summary>Pasar de un recordatorio a una plantilla y de vuelta (tanda E4, punto 23).</summary>
public static class Plantillas
{
    public const int LargoMaximo = 60;

    public static Plantilla Desde(Recordatorio r, string nombre) => new()
    {
        Nombre = Nombre(nombre, r.Titulo),
        Titulo = r.Titulo,
        Descripcion = r.Descripcion ?? "",
        DescripcionFormato = r.DescripcionFormato,
        Importancia = r.Importancia,
        Tipo = r.Tipo,
        Hora = r.Hora,
        HoraFin = r.Hora is null ? null : r.HoraFin,
        Repeticion = r.Repeticion,
        Notificar = r.Notificar,
        AvisoAnticipado = r.AvisoAnticipado,
        Checklist = [.. r.Checklist.Select(i => i.Texto).Where(t => !string.IsNullOrWhiteSpace(t))],
        Etiquetas = [.. r.Etiquetas.Distinct()],
    };

    /// <summary>Copia la plantilla en un recordatorio nuevo. Las etiquetas que ya no existen se dejan afuera.</summary>
    public static void Aplicar(Plantilla p, Recordatorio r, Func<Guid, bool> existeEtiqueta)
    {
        r.Titulo = p.Titulo;
        r.Descripcion = p.Descripcion;
        r.DescripcionFormato = p.DescripcionFormato;
        r.Importancia = p.Importancia;
        r.Tipo = p.Tipo;
        r.Hora = p.Hora;
        r.HoraFin = p.Hora is null ? null : p.HoraFin;
        r.Repeticion = p.Repeticion;
        r.Notificar = p.Notificar;
        r.AvisoAnticipado = p.AvisoAnticipado;
        r.Checklist = [.. p.Checklist.Select(t => new ItemChecklist { Texto = t })];
        r.Etiquetas = [.. p.Etiquetas.Where(existeEtiqueta).Distinct()];
    }

    public static string Nombre(string nombre, string respaldo)
    {
        var n = (string.IsNullOrWhiteSpace(nombre) ? respaldo : nombre).Trim();
        if (n.Length == 0) n = "Plantilla";
        return n.Length > LargoMaximo ? n[..LargoMaximo] : n;
    }
}
