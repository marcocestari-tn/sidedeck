# Contributing

Thank you for wanting to make SideDeck better. It is a free project, given to the community: issues, ideas,
translations and pull requests are all welcome.

## Before you start

- Read [AGENTS.md](AGENTS.md) (in Italian): it is the map of the code and the list of rules the project
  follows. The most important ones are below.
- For anything bigger than a fix, open an issue first and say what you would like to do.

## Rules that do not bend

- **The security model stays as it is** (see [SECURITY.md](SECURITY.md)): editor and control APIs on
  localhost only; devices send "widget touched", never a command of their own; nothing the user asks for runs
  with the service's privileges; the helper is never elevated.
- **A new action or a new widget that controls something** follows the same path as the existing ones: a
  closed list of commands, the target read on the PC from the saved layout, defined only in the editor.
- **No personal data** in the repository: no device identifiers, addresses, profile paths, screenshots with
  private content.
- **New dependencies** only when really needed, declared in the pull request with origin and license, and
  added to `THIRD-PARTY-NOTICES.md` and `third_party/CREDITS.txt`.

## Style

- A polished product: looks, wording and details matter as much as behaviour.
- Dashboards never scroll vertically and are readable from a distance.
- The editor shows exactly what is in the configuration: no hidden settings.
- Reuse the common pieces (`web/src/editor/ui/`, the `.glass` class) before writing new markup or CSS.
- Comments in the code are in Italian. **No interface text is written in the code**: every text is a key in
  `locales/en.json` and `locales/it.json` (`tr('…')` in the pages, `Texts.T("…")` in C#). A change that adds
  a text adds it to both files; `node tools/check-locales.mjs` must end with "All good".
- **A new language** is one file, `locales/<code>.json`: the steps are in the
  [README](README.md#languages). You don't need to know the code to send one.

## Building and trying

Build steps are in the [README](README.md). Try your change on a **test instance** (another port, its own
data folder), not on an installed service:

```powershell
dist\stage\SideDeck.Service.exe --SideDeck:Port=8751 --SideDeck:DataDir=$env:TEMP\sidedeck-try
```

Quick checks before a pull request: `dotnet build` of the two projects; in `web`,
`npx --no-install tsc --noEmit -p .` and `npm run build`; `node tools/check-locales.mjs`; then open the dashboard and the editor in a browser
and look at what you changed.

## License

By contributing you agree that your contribution is released under the [MIT License](LICENSE).
