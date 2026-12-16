using Acordate.Models;
using Acordate.Services.Sync;
using Acordate.Storage;

namespace Acordate.Services;

/// <summary>Casos de uso de los recordatorios: tablero, rutinas y archivo (diseño §8).</summary>
public sealed class RecordatoriosService(IRepositorio<Recordatorio> repo, ConfiguracionService cfg, TimeProvider tiempo, RegistroBorrados? borrados = null)
{
    public event Action? Cambio;

    private DateTime Ahora => tiempo.GetLocalNow().DateTime;

    private static bool EnTablero(Recordatorio r) => r.Tipo != TipoRecordatorio.Rutina && !r.Archivado;

    // ---- Consultas ----

    public async Task<IReadOnlyList<Recordatorio>> ObtenerTableroAsync() =>
        (await repo.ObtenerTodosAsync())
            .Where(EnTablero)
            .OrderBy(r => r.Estado).ThenBy(r => r.Orden)
            .ToList();

    /// <summary>Todo lo no archivado, de cualquier tipo (lo usa el Inicio).</summary>
    public async Task<IReadOnlyList<Recordatorio>> ObtenerActivosAsync() =>
        (await repo.ObtenerTodosAsync()).Where(r => !r.Archivado).ToList();

    /// <summary>Todos, archivados incluidos (lo usa la búsqueda global).</summary>
    public Task<IReadOnlyList<Recordatorio>> ObtenerTodosAsync() => repo.ObtenerTodosAsync();

    public async Task<IReadOnlyList<Recordatorio>> ObtenerRutinasAsync() =>
        (await repo.ObtenerTodosAsync())
            .Where(r => r.Tipo == TipoRecordatorio.Rutina && !r.Archivado)
            .OrderBy(r => r.Hora is null).ThenBy(r => r.Hora).ThenBy(r => r.Titulo, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

    public async Task<IReadOnlyList<Recordatorio>> ObtenerArchivadosAsync(string? busqueda)
    {
        var texto = busqueda?.Trim();
        return (await repo.ObtenerTodosAsync())
            .Where(r => r.Archivado)
            .Where(r => string.IsNullOrEmpty(texto) || BusquedaGlobal.Coincide(r, texto))
            .OrderByDescending(r => r.FinalizadoEn)
            .ToList();
    }

    public Task<Recordatorio?> ObtenerAsync(Guid id) => repo.ObtenerAsync(id);

    // ---- Altas y edición ----

    public async Task<Recordatorio> CrearRapidoAsync(EstadoTablero columna, string titulo)
    {
        var limpio = titulo?.Trim() ?? "";
        if (limpio.Length == 0) throw new ArgumentException("El título no puede estar vacío.", nameof(titulo));

        var nuevo = RecordatorioFactory.Crear(TipoRecordatorio.General, limpio, Ahora);
        nuevo.Estado = columna;
        nuevo.Orden = await SiguienteOrdenAsync(columna);
        await GuardarYAvisarAsync(nuevo);
        return nuevo;
    }

    /// <summary>Crea un recordatorio a partir de la carga rápida (tanda A): los valores del tipo, pisados por lo entendido.</summary>
    public async Task<Recordatorio> CrearDesdeCargaAsync(CargaRapida carga, EstadoTablero columna = EstadoTablero.Pendiente,
        IReadOnlyList<Guid>? etiquetas = null)
    {
        var titulo = carga.Titulo?.Trim() ?? "";
        if (titulo.Length == 0) throw new ArgumentException("El título no puede estar vacío.", nameof(carga));

        var nuevo = RecordatorioFactory.Crear(carga.Tipo, titulo, Ahora);
        nuevo.AvisoAnticipado = cfg.Actual.AvisoPorDefecto;
        if (carga.Fecha is { } fecha) nuevo.Fecha = fecha;
        if (carga.Hora is { } hora)
        {
            nuevo.Hora = hora;
            if (carga.HoraFin is { } fin && fin > hora) nuevo.HoraFin = fin;
        }
        if (carga.Repeticion is { } repeticion) nuevo.Repeticion = repeticion;
        if (carga.Importancia is { } importancia) nuevo.Importancia = importancia;
        nuevo.Etiquetas = etiquetas?.Distinct().ToList() ?? [];
        if (nuevo.Tipo != TipoRecordatorio.Rutina)
        {
            nuevo.Estado = columna;
            nuevo.Orden = await SiguienteOrdenAsync(columna);
        }
        await GuardarYAvisarAsync(nuevo);
        return nuevo;
    }

    public async Task CrearAsync(Recordatorio nuevo)
    {
        if (nuevo.Hora is null) nuevo.HoraFin = null;
        if (nuevo.Tipo != TipoRecordatorio.Rutina) nuevo.Orden = await SiguienteOrdenAsync(nuevo.Estado);
        // Creado directo en Finalizado: también pasa solo al Archivo después de los días configurados.
        if (nuevo.Estado == EstadoTablero.Finalizado) nuevo.FinalizadoEn ??= Ahora;
        await GuardarYAvisarAsync(nuevo);
    }

    public async Task GuardarAsync(Recordatorio editado)
    {
        if (editado.Hora is null) editado.HoraFin = null;
        var anterior = await repo.ObtenerAsync(editado.Id);
        if (editado.Tipo == TipoRecordatorio.Rutina)
        {
            // Las rutinas no viven en el tablero: no quedan finalizadas ni se archivan solas.
            editado.Estado = EstadoTablero.Pendiente;
            editado.FinalizadoEn = null;
            if (anterior?.Tipo == TipoRecordatorio.Rutina && !ReferenceEquals(anterior, editado)) GuardarReglaAnterior(anterior, editado);
            else if (anterior is not null && anterior.Tipo != TipoRecordatorio.Rutina)
            {
                // Lo que pasa a ser rutina empieza hoy: si no, la Constancia mostraría meses sin hacer que nunca tocaron.
                var hoy = DateOnly.FromDateTime(Ahora);
                if ((editado.Fecha ?? DateOnly.FromDateTime(editado.CreadoEn)) < hoy) editado.Fecha = hoy;
                editado.ReglasAnteriores = [];
            }
        }
        else if (anterior?.Tipo == TipoRecordatorio.Rutina)
        {
            // Una rutina que pasa al tablero entra al final de su columna.
            editado.Orden = await SiguienteOrdenAsync(editado.Estado);
        }

        // (Solo se puede comparar si es otra copia: el diálogo edita una; lo guardado en IndexedDB es otra.)
        if (anterior is not null && !ReferenceEquals(anterior, editado) && SoloCambioLoLocal(anterior, editado))
        {
            // Los tags y la checklist no viajan a Google: no cuenta como cambio (si no, pisaría lo que se haya movido en Google).
            editado.ActualizadoEn = anterior.ActualizadoEn;
            await GuardarMarcadoAsync(editado);
            Cambio?.Invoke();
            return;
        }
        await GuardarYAvisarAsync(editado);
    }

    /// <summary>
    /// Constancia: si cambió la repetición o la fecha, la regla vieja queda guardada hasta ayer, así el pasado no cambia.
    /// Dos cambios el mismo día guardan solo la primera (es la que regía hasta ayer).
    /// </summary>
    private void GuardarReglaAnterior(Recordatorio anterior, Recordatorio editado)
    {
        if (anterior.Repeticion is null) return;
        var cambio = anterior.Fecha != editado.Fecha
            || System.Text.Json.JsonSerializer.Serialize(anterior.Repeticion) != System.Text.Json.JsonSerializer.Serialize(editado.Repeticion);
        if (!cambio) return;

        var ayer = DateOnly.FromDateTime(Ahora).AddDays(-1);
        if (editado.ReglasAnteriores.Any(t => t.Hasta >= ayer)) return;
        // Una regla que empezaba hoy o después nunca rigió un día pasado: no hay nada que guardar.
        if ((anterior.Fecha ?? DateOnly.FromDateTime(anterior.CreadoEn)) > ayer) return;
        editado.ReglasAnteriores = [.. editado.ReglasAnteriores, new TramoRepeticion(anterior.Repeticion, anterior.Fecha, ayer)];
    }

    private static bool SoloCambioLoLocal(Recordatorio anterior, Recordatorio editado)
    {
        var sinTags = System.Text.Json.JsonSerializer.Deserialize<Recordatorio>(System.Text.Json.JsonSerializer.Serialize(editado))!;
        sinTags.Etiquetas = anterior.Etiquetas;
        sinTags.Checklist = anterior.Checklist;
        sinTags.ReglasAnteriores = anterior.ReglasAnteriores;
        sinTags.RachaEnInicio = anterior.RachaEnInicio;
        sinTags.ActualizadoEn = anterior.ActualizadoEn;
        return System.Text.Json.JsonSerializer.Serialize(sinTags) == System.Text.Json.JsonSerializer.Serialize(anterior);
    }

    /// <summary>
    /// Cambia fecha y hora (arrastrar en el Calendario). No toca los repetidos ni las rutinas:
    /// moverlos cambiaría toda la serie. Devuelve false si no cambió nada.
    /// </summary>
    public async Task<bool> ReprogramarAsync(Guid id, DateOnly fecha, TimeOnly? hora)
    {
        var r = await repo.ObtenerAsync(id);
        if (r is null || r.Repeticion is not null || r.Tipo == TipoRecordatorio.Rutina) return false;
        if (r.Fecha == fecha && r.Hora == hora) return false;

        // «Hasta» se corre con la hora, conservando la duración; sin hora, o si pasa de medianoche, se quita.
        if (r.Hora is { } antes && r.HoraFin is { } fin && hora is { } nueva)
        {
            var duracion = fin - antes;
            r.HoraFin = nueva.ToTimeSpan() + duracion < TimeSpan.FromDays(1) ? nueva.Add(duracion) : null;
        }
        else r.HoraFin = null;
        // Uno de varios días se corre entero; si ahora tiene hora, deja de durar varios días.
        r.FechaFin = hora is null && r.Fecha is { } inicio && r.FechaFin is { } ultimo && ultimo > inicio
            ? fecha.AddDays(ultimo.DayNumber - inicio.DayNumber)
            : null;
        r.Fecha = fecha;
        r.Hora = hora;
        await GuardarYAvisarAsync(r);
        return true;
    }

    /// <summary>Avisa a las vistas que cambió el día (lo usa el reloj a medianoche).</summary>
    public void AvisarCambioDeDia() => Cambio?.Invoke();

    /// <summary>Avisa a las vistas que los datos cambiaron por fuera (la sincronización con Drive).</summary>
    public void AvisarCambio() => Cambio?.Invoke();

    /// <summary>Saca un tag de todos los recordatorios (al borrarlo). No es un cambio para Google: los tags no viajan.</summary>
    public async Task QuitarEtiquetaAsync(Guid etiqueta)
    {
        var cambio = false;
        foreach (var r in await repo.ObtenerTodosAsync())
            if (r.Etiquetas.Remove(etiqueta)) { await GuardarMarcadoAsync(r); cambio = true; }
        if (cambio) Cambio?.Invoke();
    }

    /// <summary>Tilda o destilda un paso de la checklist. No cuenta como cambio para Google.</summary>
    public async Task AlternarItemAsync(Guid id, Guid itemId)
    {
        if (await repo.ObtenerAsync(id) is not { } r || r.Checklist.Find(i => i.Id == itemId) is not { } item) return;
        item.Hecho = !item.Hecho;
        await GuardarMarcadoAsync(r);
        Cambio?.Invoke();
    }

    public async Task AgregarAvanceAsync(Guid id, string texto)
    {
        var limpio = texto?.Trim() ?? "";
        if (limpio.Length == 0 || await repo.ObtenerAsync(id) is not { } r) return;

        r.Historial.Add(new Avance { Fecha = Ahora, Texto = limpio });
        await GuardarYAvisarAsync(r);
    }

    // ---- Tablero ----

    public async Task MoverAsync(Guid id, EstadoTablero destino, int indice)
    {
        var todos = await repo.ObtenerTodosAsync();
        if (todos.FirstOrDefault(r => r.Id == id) is not { } card) return;

        var origen = card.Estado;
        List<Recordatorio> Columna(EstadoTablero e) =>
            todos.Where(r => EnTablero(r) && r.Estado == e && r.Id != id).OrderBy(r => r.Orden).ToList();

        // Un recordatorio con repetición no queda en Finalizado: vuelve a Pendiente con su próxima fecha.
        if (destino == EstadoTablero.Finalizado && card.Repeticion is not null)
        {
            var completada = card.Fecha ?? DateOnly.FromDateTime(Ahora);
            // El día del mes se fija antes de avanzar la fecha (el 31 no pasa a ser 28 para siempre).
            if (card.Repeticion is { Frecuencia: FrecuenciaRepeticion.Mensual, DiaDelMes: null })
                card.Repeticion = card.Repeticion with { DiaDelMes = completada.Day };
            card.Historial.Add(new Avance { Fecha = Ahora, Texto = $"Completado el {completada:dd/MM}" });
            card.Fecha = Recurrencia.ProximaOcurrencia(card, completada.AddDays(1));
            destino = EstadoTablero.Pendiente;
            indice = int.MaxValue;
        }

        var listaDestino = Columna(destino);
        listaDestino.Insert(Math.Clamp(indice, 0, listaDestino.Count), card);

        if (destino == EstadoTablero.Finalizado && origen != EstadoTablero.Finalizado) card.FinalizadoEn = Ahora;
        else if (destino != EstadoTablero.Finalizado) card.FinalizadoEn = null;
        card.Estado = destino;
        card.ActualizadoEn = Ahora;

        var aGuardar = Renumerar(listaDestino);
        if (origen != destino) aGuardar.AddRange(Renumerar(Columna(origen)));

        foreach (var r in aGuardar) await GuardarMarcadoAsync(r);
        Cambio?.Invoke();
    }

    private static List<Recordatorio> Renumerar(List<Recordatorio> columna)
    {
        for (var i = 0; i < columna.Count; i++) columna[i].Orden = i;
        return [.. columna];
    }

    private async Task<int> SiguienteOrdenAsync(EstadoTablero columna)
    {
        var enColumna = (await repo.ObtenerTodosAsync()).Where(r => EnTablero(r) && r.Estado == columna).ToList();
        return enColumna.Count == 0 ? 0 : enColumna.Max(r => r.Orden) + 1;
    }

    // ---- Archivo ----

    public async Task<int> ArchivarVencidosAsync()
    {
        var limite = Ahora.AddDays(-cfg.Actual.DiasHastaArchivar);
        var vencidos = (await repo.ObtenerTodosAsync())
            .Where(r => !r.Archivado && r.Tipo != TipoRecordatorio.Rutina
                        && r.Estado == EstadoTablero.Finalizado && r.FinalizadoEn is { } f && f <= limite)
            .ToList();

        foreach (var r in vencidos)
        {
            r.Archivado = true;
            r.ActualizadoEn = Ahora;
            await GuardarMarcadoAsync(r);
        }

        if (vencidos.Count > 0) Cambio?.Invoke();
        return vencidos.Count;
    }

    public async Task RestaurarAsync(Guid id)
    {
        if (await repo.ObtenerAsync(id) is not { } r) return;

        // Vuelve a Pendiente (no a Finalizado): si no, se archivaría de nuevo en el próximo chequeo.
        r.Archivado = false;
        r.Estado = EstadoTablero.Pendiente;
        r.FinalizadoEn = null;
        r.Orden = await SiguienteOrdenAsync(EstadoTablero.Pendiente);
        await GuardarYAvisarAsync(r);
    }

    public async Task BorrarDefinitivoAsync(Guid id)
    {
        // El recordatorio desaparece: su evento de Google queda anotado para borrarlo en la próxima sincronización.
        if (await repo.ObtenerAsync(id) is { GoogleEventId: { } evento })
            await cfg.ActualizarAsync(c => c with { EventosGoogleABorrar = [.. c.EventosGoogleABorrar, evento] });
        await repo.BorrarAsync(id);
        if (borrados is not null) await borrados.AnotarAsync(TipoBorrado.Recordatorio, id);
        Cambio?.Invoke();
    }

    /// <summary>
    /// Deshacer un borrado: lo vuelve a guardar tal cual. Si estaba en Google, su evento ya quedó anotado para borrarse,
    /// así que vuelve sin id y se manda de nuevo en la próxima sincronización.
    /// </summary>
    public async Task RestaurarAsync(Recordatorio copia)
    {
        copia.GoogleEventId = null;
        copia.GoogleEtag = null;
        copia.UltimaSync = null;
        if (borrados is not null) await borrados.QuitarAsync(copia.Id);
        await GuardarYAvisarAsync(copia);
    }

    // ---- Rutinas ----

    public async Task MarcarRutinaAsync(Guid id, DateOnly dia, bool hecha)
    {
        if (await repo.ObtenerAsync(id) is not { } r) return;

        if (hecha) r.DiasCompletados.Add(dia);
        else r.DiasCompletados.Remove(dia);
        await GuardarYAvisarAsync(r);
    }

    /// <summary>Lo usa la sincronización con Google: guarda tal cual, sin marcarlo como cambiado localmente.</summary>
    /// Con <paramref name="contenidoCambio"/> (algo editado en Google) cuenta como cambio para Drive; lo demás (ids, etag) no.
    public async Task GuardarDesdeGoogleAsync(Recordatorio r, bool contenidoCambio = false)
    {
        if (contenidoCambio) r.ModificadoEn = tiempo.GetUtcNow().UtcDateTime;
        await repo.GuardarAsync(r);
        Cambio?.Invoke();
    }

    // Todo guardado hecho por el usuario deja la marca para juntar con Drive.
    private Task GuardarMarcadoAsync(Recordatorio r)
    {
        // En UTC: se compara con lo de otros dispositivos, que pueden estar en otra zona horaria.
        r.ModificadoEn = tiempo.GetUtcNow().UtcDateTime;
        return repo.GuardarAsync(r);
    }

    private async Task GuardarYAvisarAsync(Recordatorio r)
    {
        r.ActualizadoEn = Ahora;
        await GuardarMarcadoAsync(r);
        Cambio?.Invoke();
    }
}
