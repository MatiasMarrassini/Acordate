namespace Acordate.Models;

/// <summary>Un renglón del «To do de hoy»: una tarea para tachar o un texto suelto (un teléfono, una idea).</summary>
public sealed class RenglonTodo
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Texto { get; set; } = "";
    public bool EsTarea { get; set; }
    public bool Hecho { get; set; }
}

/// <summary>El To do de un día.</summary>
public sealed class DiaTodo
{
    public DateOnly Fecha { get; set; }
    public List<RenglonTodo> Renglones { get; set; } = [];
}

/// <summary>
/// Lo guardado del To do (solo en este dispositivo, fuera del backup y de Drive): el de hoy, y los días anteriores
/// que quedaron con cosas sin decidir qué hacer.
/// </summary>
public sealed class EstadoTodo
{
    public DiaTodo? Actual { get; set; }
    public List<DiaTodo> Pendientes { get; set; } = [];
    /// <summary>El tipo del último renglón agregado, para el próximo.</summary>
    public bool UltimoEsTarea { get; set; } = true;
}
