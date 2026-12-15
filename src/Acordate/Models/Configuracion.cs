using System.Text.Json.Serialization;

namespace Acordate.Models;

[JsonConverter(typeof(JsonStringEnumConverter<Tema>))]
public enum Tema { Sistema, Claro, Oscuro }

[JsonConverter(typeof(JsonStringEnumConverter<VistaInicio>))]
/// <summary>Vista del calendario del Inicio. DosSemanas queda por las configuraciones viejas: se muestra como Semana (tanda F3).</summary>
public enum VistaInicio { DosSemanas, Mes, Semana }

/// <summary>Preferencias del usuario (diseño §13). Los valores por defecto son los del diseño.</summary>
public sealed record Configuracion
{
    public string NombreUsuario { get; init; } = "";
    public bool Formato24h { get; init; } = true;
    public DayOfWeek PrimerDiaSemana { get; init; } = DayOfWeek.Monday;
    public int DiasHastaArchivar { get; init; } = 7;
    public TimeOnly HoraAvisoTodoElDia { get; init; } = new(9, 0);
    public Tema Tema { get; init; } = Tema.Sistema;
    public VistaInicio VistaInicio { get; init; } = VistaInicio.Semana;
    public bool BarraLateralFijada { get; init; }
    /// <summary>Claves de <c>NavItems</c> que no se muestran (tanda E2). Inicio no se puede ocultar.</summary>
    public IReadOnlyList<string> PestanasOcultas { get; init; } = [];
    /// <summary>Orden elegido de las pestañas, por clave; las que falten van al final en el orden de siempre.</summary>
    public IReadOnlyList<string> OrdenPestanas { get; init; } = [];
    /// <summary>Plantillas de recordatorios (tanda E4). Van en el backup con la configuración.</summary>
    public IReadOnlyList<Plantilla> Plantillas { get; init; } = [];
    /// <summary>Siempre angosta, sin abrirse al pasar el mouse. Si está fijada, gana fijada.</summary>
    public bool BarraLateralMinimizada { get; init; }
    public AvisoAnticipado AvisoPorDefecto { get; init; } = AvisoAnticipado.EnElMomento;
    public bool AvisarEventosGoogle { get; init; }
    /// <summary>Fondo del modo claro: clave de <c>FondosApp.Claros</c>; null = el de siempre (tanda D).</summary>
    public string? FondoClaro { get; init; }
    /// <summary>Fondo del modo oscuro: clave de <c>FondosApp.Oscuros</c>; null = el de siempre.</summary>
    public string? FondoOscuro { get; init; }
    /// <summary>Imagen de fondo propia (data URL JPEG, ya achicada). Gana sobre el color en los dos modos.</summary>
    public string? FondoImagen { get; init; }
    /// <summary>Los tags (diseño de tags): recordatorios y notas guardan sus ids.</summary>
    public IReadOnlyList<Etiqueta> Etiquetas { get; init; } = [];
    /// <summary>Calendarios de Google cuyos eventos se muestran (diseño §11.2).</summary>
    public IReadOnlyList<string> CalendariosGoogle { get; init; } = [];
    /// <summary>Calendar está andando en este dispositivo (no viaja). Antes del inicio único era «hay sesión con Google».</summary>
    public bool GoogleConectado { get; init; }
    /// <summary>La persona quiere usar Google Calendar: viaja con la cuenta, así vale en todos sus dispositivos.</summary>
    public bool UsarCalendarGoogle { get; init; }
    /// <summary>Este dispositivo ya pasó por la migración al inicio único (no viaja: se hace una sola vez por dispositivo).</summary>
    public bool MigradoInicioUnico { get; init; }
    /// <summary>La bienvenida ya se completó en este dispositivo (no viaja: «Borrar todo» la vuelve a mostrar).</summary>
    public bool BienvenidaCompletada { get; init; }

    // ---- Fase 6b: el calendario «Acordate» ----
    /// <summary>Id del calendario propio en Google; null hasta la primera sincronización.</summary>
    public string? CalendarioAcordateId { get; init; }
    /// <summary>Para traer solo lo que cambió en el calendario «Acordate».</summary>
    public string? SyncTokenAcordate { get; init; }
    /// <summary>Eventos de recordatorios borrados definitivamente que todavía hay que borrar en Google.</summary>
    public IReadOnlyList<string> EventosGoogleABorrar { get; init; } = [];

    /// <summary>Último cambio de lo que viaja a Drive (ver <c>ConfigViajera</c>).</summary>
    public DateTime ModificadoEn { get; init; }
}
