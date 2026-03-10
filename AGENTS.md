# AGENTS.md

## Repo Rules (GoodWeb)
- UI must be WPF native only. No HTML shell.
- Website rendering must be real WebView2 URL navigation.
- Multi-site switching must not recreate hidden sites by default.
- Logging defaults to local-only, sanitized URL, no content/input capture.
- Any script injection must be minimal allowlist and documented.

## Build/Test
- `dotnet build`
- `dotnet test`

## Required docs updates on change
- Add a `docs/PROGRESS.md` entry.
- Update `docs/DEPENDENCIES.md` if adding packages.
- Update `docs/KNOWN_LIMITATIONS.md` for uncertain behavior.

## Layering
- `src/App` -> `src/Core` + `src/Platform` + `src/Diagnostics`
- `src/Core` must not depend on UI/WebView2.
