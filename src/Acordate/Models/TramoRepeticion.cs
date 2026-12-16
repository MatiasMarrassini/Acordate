namespace Acordate.Models;

/// <summary>
/// Una regla de repetición vieja de una rutina y hasta qué día valió (tanda Constancia).
/// <see cref="Fecha"/> es la fecha que tenía la rutina entonces: de ella sale el día de la semana o del mes
/// cuando la regla no los fija. Así, cambiar la repetición vale de hoy en adelante y no reescribe el pasado.
/// </summary>
public sealed record TramoRepeticion(Repeticion? Repeticion, DateOnly? Fecha, DateOnly Hasta);
