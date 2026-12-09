using System.Text.Json.Serialization;

namespace Acordate.Models;

[JsonConverter(typeof(JsonStringEnumConverter<Tema>))]
public enum Tema { Sistema, Claro, Oscuro }

[JsonConverter(typeof(JsonStringEnumConverter<VistaInicio>))]
public enum VistaInicio { DosSemanas, Mes }

/// <summary>Preferencias del usuario (diseño §13). Los valores por defecto son los del diseño.</summary>
public sealed record Configuracion
{
    public string NombreUsuario { get; init; } = "";
    public bool Formato24h { get; init; } = true;
    public DayOfWeek PrimerDiaSemana { get; init; } = DayOfWeek.Monday;
    public int DiasHastaArchivar { get; init; } = 7;
    public TimeOnly HoraAvisoTodoElDia { get; init; } = new(9, 0);
    public Tema Tema { get; init; } = Tema.Sistema;
    public VistaInicio VistaInicio { get; init; } = VistaInicio.DosSemanas;
    public bool BarraLateralFijada { get; init; }
    public AvisoAnticipado AvisoPorDefecto { get; init; } = AvisoAnticipado.EnElMomento;
    public bool AvisarEventosGoogle { get; init; }
    /// <summary>Calendarios de Google cuyos eventos se muestran (diseño §11.2).</summary>
    public IReadOnlyList<string> CalendariosGoogle { get; init; } = [];
    /// <summary>Había sesión con Google: al abrir se intenta reconectar en silencio.</summary>
    public bool GoogleConectado { get; init; }
}
