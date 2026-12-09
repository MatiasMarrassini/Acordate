namespace Acordate.Models;

/// <summary>Crea recordatorios con los valores por defecto de cada tipo (diseño §8.1).</summary>
public static class RecordatorioFactory
{
    public static Recordatorio Crear(TipoRecordatorio tipo, string titulo, DateTime ahora)
    {
        var r = new Recordatorio
        {
            Id = Guid.NewGuid(),
            Titulo = titulo,
            Tipo = tipo,
            Estado = EstadoTablero.Pendiente,
            CreadoEn = ahora,
            ActualizadoEn = ahora,
        };

        switch (tipo)
        {
            case TipoRecordatorio.Rutina:
                r.Notificar = true;
                r.Importancia = Importancia.Baja;
                r.Repeticion = new Repeticion(FrecuenciaRepeticion.Diaria);
                r.EnviarAGoogle = false;
                break;
            case TipoRecordatorio.General:
                r.Notificar = false;
                r.Importancia = Importancia.Baja;
                r.EnviarAGoogle = false;
                break;
            case TipoRecordatorio.Importante:
                r.Notificar = true;
                r.Importancia = Importancia.Alta;
                r.Fecha = DateOnly.FromDateTime(ahora);
                r.EnviarAGoogle = true;
                break;
        }

        return r;
    }
}
