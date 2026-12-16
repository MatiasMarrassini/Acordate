namespace Acordate.Models;

public sealed class Recordatorio : IEntidad
{
    public Guid Id { get; set; }
    public string Titulo { get; set; } = "";
    public string? Descripcion { get; set; }

    public TipoRecordatorio Tipo { get; set; }
    public Importancia Importancia { get; set; }

    /// <summary>Sin fecha = recordatorio general sin vencimiento.</summary>
    public DateOnly? Fecha { get; set; }
    /// <summary>Sin hora = "todo el día".</summary>
    public TimeOnly? Hora { get; set; }
    /// <summary>Hasta qué hora (mismo día). Solo con <see cref="Hora"/>; sin fin, los textos muestran solo la hora de inicio.</summary>
    public TimeOnly? HoraFin { get; set; }
    /// <summary>Último día de un recordatorio de todo el día que dura varios días (tanda E3). Solo sin hora y sin repetición.</summary>
    public DateOnly? FechaFin { get; set; }
    /// <summary>La descripción con formato (Delta de Quill, tanda E4). <see cref="Descripcion"/> sigue siendo el texto plano.</summary>
    public string? DescripcionFormato { get; set; }
    public Repeticion? Repeticion { get; set; }

    public bool Notificar { get; set; }
    public AvisoAnticipado AvisoAnticipado { get; set; }

    public EstadoTablero Estado { get; set; }
    public int Orden { get; set; }
    /// <summary>Para rutinas: días en los que se marcó como hecha.</summary>
    public HashSet<DateOnly> DiasCompletados { get; set; } = [];
    /// <summary>Rutinas: las reglas de repetición que tuvo antes, ordenadas por <see cref="TramoRepeticion.Hasta"/>. Solo locales.</summary>
    public List<TramoRepeticion> ReglasAnteriores { get; set; } = [];
    /// <summary>Rutinas: aparece en el cuadro «Rachas» del Inicio. Solo local.</summary>
    public bool RachaEnInicio { get; set; }

    public bool EnviarAGoogle { get; set; }
    public List<Avance> Historial { get; set; } = [];
    /// <summary>Pasos tildables (tanda D). No viajan a Google.</summary>
    public List<ItemChecklist> Checklist { get; set; } = [];
    /// <summary>Ids de sus tags (ver <see cref="Etiqueta"/>).</summary>
    public List<Guid> Etiquetas { get; set; } = [];

    public DateTime CreadoEn { get; set; }
    public DateTime ActualizadoEn { get; set; }
    /// <summary>Último cambio de cualquier tipo (para juntar con Drive). <see cref="ActualizadoEn"/> sigue siendo el de Google.</summary>
    public DateTime ModificadoEn { get; set; }
    public DateTime? FinalizadoEn { get; set; }
    public bool Archivado { get; set; }

    public string? GoogleEventId { get; set; }
    public string? GoogleEtag { get; set; }
    public DateTime? UltimaSync { get; set; }
}
