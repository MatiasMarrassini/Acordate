using Acordate.Models;

namespace Acordate.Tests.Models;

public class RecordatorioFactoryTests
{
    [Fact]
    public void Rutina_NotificaConImportanciaBajaRepeticionDiariaYNoVaAGoogle()
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Rutina, "Sacar la basura", new DateTime(2026, 12, 9, 10, 0, 0));
        Assert.True(r.Notificar);
        Assert.Equal(Importancia.Baja, r.Importancia);
        Assert.Equal(FrecuenciaRepeticion.Diaria, r.Repeticion!.Frecuencia);
        Assert.False(r.EnviarAGoogle);
    }

    [Fact]
    public void General_NoNotificaImportanciaBajaSinFechaNiGoogle()
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.General, "Proyecto asistente", new DateTime(2026, 12, 9));
        Assert.False(r.Notificar);
        Assert.Equal(Importancia.Baja, r.Importancia);
        Assert.Null(r.Fecha);
        Assert.False(r.EnviarAGoogle);
    }

    [Fact]
    public void Importante_NotificaImportanciaAltaVaAGoogleConFechaDeHoy()
    {
        var ahora = new DateTime(2026, 12, 9, 10, 0, 0);
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Importante, "Comida perro", ahora);
        Assert.True(r.Notificar);
        Assert.Equal(Importancia.Alta, r.Importancia);
        Assert.True(r.EnviarAGoogle);
        Assert.Equal(new DateOnly(2026, 12, 9), r.Fecha);
    }

    [Fact]
    public void Crear_AsignaIdNuevoEstadoPendienteYFechasDeAuditoria()
    {
        var ahora = new DateTime(2026, 12, 9, 10, 0, 0);
        var r = RecordatorioFactory.Crear(TipoRecordatorio.General, "x", ahora);
        Assert.NotEqual(Guid.Empty, r.Id);
        Assert.Equal(EstadoTablero.Pendiente, r.Estado);
        Assert.Equal(ahora, r.CreadoEn);
        Assert.Equal(ahora, r.ActualizadoEn);
        Assert.Empty(r.Historial);
        Assert.Empty(r.DiasCompletados);
    }
}
