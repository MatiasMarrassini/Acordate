using Acordate.Services.Sync;

namespace Acordate.Tests.Fakes;

/// <summary>Drive en memoria, con fallas programables.</summary>
public sealed class ClienteDriveFalso : IClienteDrive
{
    private int _version;
    private int? _fallaSubida;
    private bool _fallaSubidaPendiente;

    public bool Configurado { get; set; } = true;
    public bool DaToken { get; set; } = true;
    public string Cuenta { get; set; } = "yo@example.com";
    public int? FallaBajada { get; set; }
    public bool Revocado { get; private set; }
    public string? Id { get; private set; }
    public string? Json { get; set; }
    public string? Version => Id is null ? null : _version.ToString();
    public int Subidas { get; private set; }
    public int Bajadas { get; private set; }
    /// <summary>Se ejecuta (una vez) justo después de bajar: para simular lo que pasa durante una sincronización.</summary>
    public Func<Task>? DespuesDeBajar { get; set; }

    /// <summary>Si no es null, pedir el token lo lanza (por ejemplo, 403 si no se dio el permiso de Drive).</summary>
    public ErrorDrive? ErrorToken { get; set; }

    public Task<bool> PedirTokenAsync(bool interactivo) => ErrorToken is { } e ? Task.FromException<bool>(e) : Task.FromResult(DaToken);

    public Task RevocarAsync()
    {
        Revocado = true;
        return Task.CompletedTask;
    }

    public string? Nombre { get; set; }
    public Task<CuentaDrive> CuentaAsync() => Task.FromResult(new CuentaDrive(Cuenta, Nombre));

    public async Task<(string? Id, string? Json, string? Version)> BajarAsync()
    {
        Bajadas++;
        if (FallaBajada is { } f) throw new ErrorDrive(f == 0 ? null : f, "falla programada");
        var bajado = (Id, Json, Version);
        if (DespuesDeBajar is { } despues)
        {
            DespuesDeBajar = null;
            await despues();
        }
        return bajado;
    }

    public Task<string> SubirAsync(string? id, string json, string? versionEsperada)
    {
        if (_fallaSubidaPendiente)
        {
            _fallaSubidaPendiente = false;
            throw new ErrorDrive(_fallaSubida, "falla programada");
        }
        if (id is not null && versionEsperada != Version) throw new ErrorDrive(412, "la versión cambió");
        Id ??= "archivo-1";
        Json = json;
        _version++;
        Subidas++;
        return Task.FromResult(Version!);
    }

    public Task BorrarArchivoAsync(string id)
    {
        Id = null;
        Json = null;
        return Task.CompletedTask;
    }

    /// <summary>La próxima subida falla (null = sin red).</summary>
    public void FallarProximaSubida(int? status)
    {
        _fallaSubida = status;
        _fallaSubidaPendiente = true;
    }

    /// <summary>Pone un archivo como si lo hubiera subido otro dispositivo.</summary>
    public void PonerArchivo(string json)
    {
        Id ??= "archivo-1";
        Json = json;
        _version++;
    }

    /// <summary>Otro dispositivo subió algo: la versión cambia (el contenido se puede poner con <see cref="Json"/>).</summary>
    public void CambiarVersionPorOtroDispositivo() => _version++;
}
