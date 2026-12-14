// Adónde llevan los botones: en tu compu, a la app de desarrollo; publicada, a la carpeta app/ al lado de la landing.
function urlApp(empezar) {
  const local = location.hostname === "localhost" || location.hostname === "127.0.0.1";
  const base = local ? "http://localhost:5278/" : "app/";
  return empezar ? `${base}?empezar=${empezar}` : base;
}

document.querySelectorAll("a[data-app]").forEach(a => { a.href = urlApp(a.dataset.app || null); });

// Vista de ejemplo (solo en la landing).
const nombre = document.getElementById("nombre");
if (nombre) {
  const ahora = new Date(), h = ahora.getHours();
  document.getElementById("momento").textContent = h >= 5 && h < 13 ? "Buen día" : h >= 13 && h < 20 ? "Buenas tardes" : "Buenas noches";
  const dias = ["Domingo", "Lunes", "Martes", "Miércoles", "Jueves", "Viernes", "Sábado"];
  const meses = ["enero", "febrero", "marzo", "abril", "mayo", "junio", "julio", "agosto", "septiembre", "octubre", "noviembre", "diciembre"];
  document.getElementById("fecha").textContent = `${dias[ahora.getDay()]} ${ahora.getDate()} de ${meses[ahora.getMonth()]}`;

  const lunes = new Date(ahora);
  lunes.setDate(ahora.getDate() - ((ahora.getDay() + 6) % 7));
  const chips = { 1: '<span class="chip c3">Gimnasio</span>', 3: '<span class="chip c1">Pagar la luz</span>', 4: '<span class="chip c2">Turno médico</span>', 5: '<span class="chip c1">Cumple Ana</span>' };
  const iniciales = ["L", "M", "M", "J", "V", "S", "D"];
  let html = "";
  for (let d = 0; d < 7; d++) {
    const f = new Date(lunes);
    f.setDate(lunes.getDate() + d);
    const hoy = f.toDateString() === ahora.toDateString();
    html += `<div class="dia${hoy ? " hoy" : ""}"><b>${iniciales[d]} ${f.getDate()}</b>${chips[d] || ""}</div>`;
  }
  document.getElementById("semana").innerHTML = html;

  // El nombre va cambiando, salvo que se pida menos movimiento.
  if (!matchMedia("(prefers-reduced-motion: reduce)").matches) {
    const nombres = ["Lucía", "Joaquín", "Sofía", "Tomás", "Martina", "Mateo", "Valentina", "Benjamín", "Camila", "Santiago", "Julieta", "Facundo"];
    let i = 0;
    setInterval(() => {
      nombre.classList.add("saliendo");
      setTimeout(() => { i = (i + 1) % nombres.length; nombre.textContent = nombres[i]; nombre.classList.remove("saliendo"); }, 400);
    }, 2600);
  }
}
