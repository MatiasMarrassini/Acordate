using System.Reflection;
using Microsoft.JSInterop;

namespace Acordate.Services;

/// <summary>
/// Versión nueva publicada. El navegador la baja sola pero la deja esperando hasta que se cierren todas las pestañas
/// de Acordate (con el navegador siempre abierto, nunca); acá se avisa y se cambia cuando el usuario toca «Actualizar».
/// </summary>
public sealed class VersionApp(IJSRuntime js)
{
    private DotNetObjectReference<VersionApp>? _ref;
    private Task<IJSObjectReference>? _modulo;

    public bool HayNueva { get; private set; }
    public event Action? Cambio;

    private Task<IJSObjectReference> Modulo() =>
        _modulo ??= js.InvokeAsync<IJSObjectReference>("import", "./js/acordate-version.js").AsTask();

    public async Task IniciarAsync()
    {
        _ref ??= DotNetObjectReference.Create(this);
        await (await Modulo()).InvokeVoidAsync("vigilar", _ref);
    }

    [JSInvokable]
    public void NuevaVersion()
    {
        if (HayNueva) return;
        HayNueva = true;
        Cambio?.Invoke();
    }

    /// <summary>Pasa a la versión nueva y recarga la página.</summary>
    public async Task ActualizarAsync() => await (await Modulo()).InvokeVoidAsync("actualizar");

    /// <summary>La versión que está corriendo, para mostrar en Configuración (p. ej. «Versión del 17/12/2026 · 84c110b»).</summary>
    public static string Texto { get; } = Formatear(
        typeof(VersionApp).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion,
        typeof(VersionApp).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == "FechaCompilacion")?.Value);

    /// <param name="informacional">«1.0.0+&lt;commit&gt;»: el SDK le agrega el commit de git al compilar.</param>
    /// <param name="fecha">Fecha de compilación, «aaaa-mm-dd».</param>
    public static string Formatear(string? informacional, string? fecha)
    {
        var partes = (informacional ?? "").Split('+', 2);
        var commit = partes.Length > 1 && partes[1].Length > 0 ? partes[1][..Math.Min(7, partes[1].Length)] : null;
        var texto = DateOnly.TryParseExact(fecha, "yyyy-MM-dd", out var dia)
            ? $"Versión del {dia:dd/MM/yyyy}"
            : $"Versión {partes[0]}".TrimEnd();
        return commit is null ? texto : $"{texto} · {commit}";
    }
}
