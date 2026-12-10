using Acordate.Models;

namespace Acordate.Services.Google;

public enum EstadoGoogle { SinConfigurar, Desconectado, Conectando, Conectado, Reconectar, Error }

/// <summary>Una respuesta de Google que no fue 2xx; <see cref="Status"/> null = falla de red.</summary>
public sealed class ErrorGoogle(int? status, string mensaje) : Exception(mensaje)
{
    public int? Status { get; } = status;
}

/// <summary>Acceso a Google: token (Google Identity Services) y la API REST de Calendar v3. Solo lectura en la fase 6a.</summary>
public interface IClienteGoogle
{
    /// <summary>Hay Client ID configurado.</summary>
    bool Configurado { get; }
    /// <summary>Con <paramref name="interactivo"/> = false no abre ventanas. Devuelve si quedó un token válido.</summary>
    Task<bool> PedirTokenAsync(bool interactivo);
    DateTime? TokenVenceEn { get; }
    Task RevocarAsync();
    Task<IReadOnlyList<CalendarioGoogle>> CalendariosAsync();
    /// <summary>Los eventos (con las repeticiones expandidas) entre las dos fechas, juntando todas las páginas.</summary>
    Task<IReadOnlyList<EventoExterno>> EventosAsync(CalendarioGoogle cal, DateTime desde, DateTime hasta);
}
