# Acordate

**Your personal secretary: reminders, notes and a calendar in one place.**

[![Build and deploy](https://github.com/MatiasMarrassini/Acordate/actions/workflows/publicar.yml/badge.svg)](https://github.com/MatiasMarrassini/Acordate/actions/workflows/publicar.yml)
![Tests](https://img.shields.io/badge/tests-1188%20passing-brightgreen)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)
![Blazor WebAssembly](https://img.shields.io/badge/Blazor-WebAssembly-5C2D91)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)

**[Open the app](https://matiasmarrassini.github.io/Acordate/app/)** · [Landing page](https://matiasmarrassini.github.io/Acordate/)

Acordate is a Blazor WebAssembly app that runs entirely in the browser. You can start as a guest with no account, or sign in with Google so your data follows you to every device through your own Google Drive. It is a PWA, so it installs like a native app and works offline. The UI is in Spanish (it was built for daily use in Argentina).

![Month view of the calendar on desktop](docs/capturas/compu-calendario.png)

<table>
  <tr>
    <td><img src="docs/capturas/compu-inicio.png" alt="Home: the week at a glance on desktop"></td>
    <td><img src="docs/capturas/compu-notas.png" alt="Notes on desktop"></td>
  </tr>
</table>

<p align="center">
  <img src="docs/capturas/celu-inicio.png" width="230" alt="Home on a phone: three days at a time">
  &nbsp;
  <img src="docs/capturas/celu-calendario.png" width="230" alt="Compact month on a phone">
  &nbsp;
  <img src="docs/capturas/celu-notas.png" width="230" alt="Notes on a phone">
</p>

## Features

- **Home dashboard.** A greeting, this week's calendar, what matters most and today's routine.
- **Reminders.** Three kinds (routine, general, important), importance levels, repetition rules, checklists, progress notes, streaks for routines and browser notifications. Pending items live on a Trello-style board with drag and drop.
- **Natural-language quick add.** Type `mañana 18 turno médico importante` and it becomes an important reminder for tomorrow at 18:00. Dates, times, `#tags` and keywords are parsed as you type.
- **Calendar.** Month and week views, drag to reschedule, a month picker, infinite scrolling through months, printing and `.ics` export.
- **Notes.** Rich text (Quill), checkable lists, colors, pinning, tags and full-text search.
- **Google integration.** Two-way sync with Google Calendar, and every reminder and note synced to the user's own Google Drive (the hidden app-data folder, so the files never clutter their Drive).
- **Optional AI.** "Improve with AI" for notes and date extraction, with the user's own key for Claude, Gemini or OpenAI. Keys stay in the browser.
- **Built for phones too.** Below 700 px the app switches to a bottom tab bar, full-screen dialogs, a three-day week and a compact month with colored dots.
- **Everything else.** Global search, tags, keyboard shortcuts, light and dark themes, backup and restore, and a Spanish-first UI.

## Architecture

There is no backend. Everything runs in the browser, and the only network calls go to Google (sign-in, Calendar, Drive) and, if the user turns it on, to an AI provider.

```
Blazor WebAssembly (.NET 10, C#)
├── Pages / Components   MudBlazor UI, scoped CSS
├── Services             domain logic: recurrence, quick-add parser, agenda, sync, AI
├── Storage              IndexedDB through a small JS interop layer
└── wwwroot/js           thin JS modules: IndexedDB, notifications, shortcuts, Quill, viewport
```

Some decisions worth mentioning:

- **Local first.** Data lives in IndexedDB, so the app works offline and opens instantly. Google Drive sync merges changes per item and keeps a record of deletions, so two devices editing at once don't lose data.
- **Small first load.** Only the reduced ICU data set for Western European languages is shipped, and the AI clients talk to the providers over plain HTTP instead of pulling in an SDK. The first visit downloads about 4 MB.
- **Testable time and I/O.** Dates come from `TimeProvider`, and storage, Google and AI clients sit behind interfaces, so the logic is tested with in-memory fakes and a fixed clock.
- **Static hosting.** GitHub Actions runs the tests, publishes the app and deploys it, together with the landing page, to GitHub Pages on every push to `main`.

## Tests

1,188 tests with xUnit and [bUnit](https://bunit.dev/). They cover the domain logic (recurrence, the quick-add parser, sync merging) and render the real Razor components to check what the user sees and does. The project was built test first.

```bash
dotnet test Acordate.slnx
```

## Running it locally

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
git clone https://github.com/MatiasMarrassini/Acordate.git
cd Acordate
dotnet run --project src/Acordate
```

Then open the URL it prints and continue as a guest. Google sign-in only works on the origins registered for the app's OAuth client.

## Repository layout

| Path | What's there |
|---|---|
| `src/Acordate` | The Blazor WebAssembly app |
| `tests/Acordate.Tests` | xUnit and bUnit tests |
| `landing` | The static landing page, privacy policy and terms |
| `scripts` | Build scripts that assemble the site for GitHub Pages |
| `docs` | Design documents (in Spanish) |

## License

[MIT](LICENSE) © 2026 Matías Marrassini
