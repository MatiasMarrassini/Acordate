using Acordate.Models;

namespace Acordate.Components.Calendario;

/// <summary>El recordatorio que se está arrastrando y el día de donde salió, compartido entre las grillas de varios meses.</summary>
public sealed class ArrastreCalendario
{
    public Recordatorio? Item { get; set; }
    /// <summary>El día del chip que se agarró: uno de varios días se ve en cada uno y se corre lo mismo que se movió ese chip.</summary>
    public DateOnly Origen { get; set; }
}
