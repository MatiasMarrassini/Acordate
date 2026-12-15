# Ayuda y comentarios — diseño corto

**Para qué:** que quien use Acordate pueda mandar una sugerencia o reportar un problema sin salir de la app, y encontrar las páginas legales.

**Qué se hace:** una sección nueva al final de Configuración, «Ayuda y comentarios» (`ayuda`):
- «Mandar una sugerencia»: enlace `mailto:` a `marrassinimatias+acordate-sugerencias@gmail.com`, asunto «Sugerencia para Acordate», cuerpo con una guía corta.
- «Reportar un problema»: `mailto:` a `marrassinimatias+acordate-bugs@gmail.com`, asunto «Problema en Acordate», cuerpo con «Qué pasó», «Qué esperabas que pasara», «Cómo hacer que pase de nuevo», y al final el navegador (`navigator.userAgent`) y la fecha. Quien escribe ve todo antes de mandar.
- Debajo, las dos direcciones con «Copiar» (para quien no tiene un programa de correo configurado).
- Enlaces a Privacidad, Condiciones y Créditos de la landing publicada, en una pestaña nueva.

**Enfoques:** mail (elegido: sin terceros ni cuentas, gratis); Issues de GitHub (descartado: exige cuenta y es público); formulario externo (descartado: suma un tercero con datos y cambia la CSP).

**Decisiones mías:** los enlaces legales apuntan a la dirección publicada (`https://matiasmarrassini.github.io/Acordate/…`), porque en local la landing no vive junto a la app. Los textos del mail se codifican con `%20` (no `+`), que es lo que entienden los programas de correo.
