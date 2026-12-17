namespace Acordate.Services;

public static class RutaPagina
{
    /// <summary>La ruta sin consulta, ancla ni barra final: cambia solo al pasar a otra página (para animar la entrada).</summary>
    public static string Clave(string rutaRelativa)
    {
        var fin = rutaRelativa.IndexOfAny(['?', '#']);
        var ruta = fin >= 0 ? rutaRelativa[..fin] : rutaRelativa;
        return ruta.TrimEnd('/');
    }
}
