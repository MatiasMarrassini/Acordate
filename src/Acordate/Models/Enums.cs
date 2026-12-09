using System.Text.Json.Serialization;

namespace Acordate.Models;

// Los enums se guardan como texto (en IndexedDB y en los backups) para que reordenarlos no cambie el significado de los datos.
// Los valores numéricos viejos se siguen leyendo.

[JsonConverter(typeof(JsonStringEnumConverter<TipoRecordatorio>))]
public enum TipoRecordatorio { Rutina, General, Importante }

[JsonConverter(typeof(JsonStringEnumConverter<Importancia>))]
public enum Importancia { Baja, Media, Alta, Urgente }

[JsonConverter(typeof(JsonStringEnumConverter<EstadoTablero>))]
public enum EstadoTablero { Pendiente, EnCurso, Finalizado }

[JsonConverter(typeof(JsonStringEnumConverter<FrecuenciaRepeticion>))]
public enum FrecuenciaRepeticion { Diaria, Semanal, Mensual }

[JsonConverter(typeof(JsonStringEnumConverter<AvisoAnticipado>))]
public enum AvisoAnticipado { EnElMomento, Minutos5, Minutos15, Hora1, Dia1 }
