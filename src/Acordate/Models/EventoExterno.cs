using System.Security.Cryptography;
using System.Text;

namespace Acordate.Models;

/// <summary>Un evento traído de Google Calendar (diseño §11.2). Solo lectura: no es un recordatorio.</summary>
public sealed class EventoExterno : IEntidad
{
    public Guid Id { get; set; }
    public string GoogleId { get; set; } = "";
    public string CalendarioId { get; set; } = "";
    public string Titulo { get; set; } = "";
    public DateTime Inicio { get; set; }
    /// <summary>En los de todo el día es exclusivo, como en Google (00:00 del día siguiente al último).</summary>
    public DateTime Fin { get; set; }
    public bool TodoElDia { get; set; }
    public string? Color { get; set; }
    public string? Ubicacion { get; set; }
    public string? Enlace { get; set; }
    /// <summary>El <c>updated</c> de Google, en hora local.</summary>
    public DateTime ActualizadoEn { get; set; }

    public DateOnly PrimerDia => DateOnly.FromDateTime(Inicio);

    public DateOnly UltimoDia
    {
        get
        {
            var ultimo = TodoElDia
                ? DateOnly.FromDateTime(Fin).AddDays(-1)
                : DateOnly.FromDateTime(Fin.TimeOfDay == TimeSpan.Zero && Fin > Inicio ? Fin.AddTicks(-1) : Fin);
            return ultimo < PrimerDia ? PrimerDia : ultimo;
        }
    }

    /// <summary>Id estable entre sincronizaciones: el mismo evento conserva su Id (y sus claves de aviso).</summary>
    public static Guid IdPara(string calendarioId, string googleId) =>
        new(SHA256.HashData(Encoding.UTF8.GetBytes($"{calendarioId}|{googleId}")).AsSpan(0, 16));
}
