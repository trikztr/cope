# COPE — CS2 demo stats

[![CI](https://github.com/trikztr/cope/actions/workflows/ci.yml/badge.svg)](https://github.com/trikztr/cope/actions/workflows/ci.yml)
[![License: PolyForm Noncommercial 1.0.0](https://img.shields.io/badge/license-PolyForm%20Noncommercial%201.0.0-blue)](LICENSE.md)

COPE analyzes Counter-Strike 2 demos locally and turns them into a sortable
table of aim, duel and movement stats. Multiple demos can be combined into one
sample, and raw, zip, rar, gzip, bzip2 and zstd files are accepted. No accounts, no
database, no remote uploads: demos are parsed on the machine that runs the
server, then deleted.

The frontend is Vue 3 + TypeScript (Vite + Tailwind). The backend is an
ASP.NET Core minimal API. Demo parsing uses
[DemoFile.Net](https://github.com/saul/demofile-net).

## Quick start

Requirements: .NET 11 SDK and Node.js 22+.

```powershell
# From the repository root
pwsh ./scripts/run.ps1
```

`run.ps1` installs the frontend dependencies and builds the SPA if needed, then
starts the API. Open <http://localhost:5199>.

Manual equivalent:

```powershell
npm --prefix src/Cope.Web install
npm --prefix src/Cope.Web run build
dotnet run --project src/Cope.Api
```

The API listens on `http://localhost:5199` only. It is not exposed on the LAN
by default.

### Where is my downloaded demo?

In CS2, open **Your Matches** → select a match → **Download**. The raw demo is
saved next to the game:

```text
C:\Program Files (x86)\Steam\steamapps\common\Counter-Strike Global Offensive\game\csgo\replays\*.dem
```

Upload one or more `.dem` files. COPE also accepts `.zip` and `.rar` archives
(including HLTV match archives with multiple demos) and single-demo `.gz`,
`.bz2` or `.zst` files. Each demo is analyzed and the player counters are merged
by Steam ID.

### Supported uploads

| Format | Notes |
| --- | --- |
| `.dem` | Raw CS2 demo |
| `.zip` | One or more `.dem` (or `.dem.gz` / `.dem.bz2` / `.dem.zst`) entries |
| `.rar` | Single-volume RAR with one or more raw `.dem` entries, e.g. an HLTV match archive |
| `.gz`, `.bz2`, `.zst` | Single compressed demo |

Uploads are limited to 4 GB per request, 25 files, 1 GB per decompressed demo
and 4 GB of decompressed demos in total. Zip/RAR entry counts, declared sizes
and compression ratios are checked before extraction; decompression is also
output-capped. These limits protect against archive bombs and path traversal
even though the app is currently intended for local use.

RAR extraction uses the bundled 7-Zip native library through SharpSevenZip, so
RAR5/RAR7 HLTV archives work. Multi-volume RAR archives and password-protected
archives are rejected.

### Combining demos

Select several demos at once, or upload a zip containing several. Players are
matched by Steam ID (bots by name). Raw counters are summed across demos;
percentages are recalculated from the totals, not averaged. The **Demos**
column shows each player's sample size. Team labels are per demo, so players
who appear in more than one demo show `Mixed`.

## Development

Run the API and the Vite dev server in two terminals:

```powershell
dotnet run --project src/Cope.Api
```

```powershell
npm --prefix src/Cope.Web run dev
```

Vite runs on <http://localhost:5173> and proxies `/api` to the API on port
5199. `npm run build` writes the production bundle into
`src/Cope.Api/wwwroot`, which the API serves as a single-page app.

Run the tests:

```powershell
dotnet test
```

To exercise the parser against a real demo, point `COPE_TEST_DEMO` at one:

```powershell
$env:COPE_TEST_DEMO = "C:\path\to\match.dem"
dotnet test
```

### CI and releases

GitHub Actions runs the frontend build, .NET build and tests on every push and
pull request. Pushing a `v*` tag creates a self-contained Windows x64 release
ZIP via `.github/workflows/release.yml`.

The release build includes the native 7-Zip library needed for RAR extraction.

## Metrics

The table shows one row per player. Click any column header to sort; click it
again to reverse the order. Missing values sort last. Use the **Team** selector
and **Player** search to narrow the table; player suggestions are limited to the
selected team. When both one team and one player are selected, the **Columns**
menu allows hiding the Team and Player columns too. **Export CSV** follows the
current filters, sort order and visible columns.

| Metric | Definition |
| --- | --- |
| **Demos** | Number of uploaded demos containing this player. Raw counters are summed across demos before percentages are calculated. |
| **Team** | Team A = players first seen on CT; Team B = players first seen on T. This keeps rosters grouped across halftime. Players in more than one demo show `Mixed`. |
| **Duels** | Non-suicide kills + deaths. |
| **Duels won** | Kills won in those duels. |
| **Duel win %** | Duels won ÷ duels. |
| **Shots fired** | Gun bullets fired. Knives, grenades and utility are excluded. |
| **Shots hit** | Shots that produced at least one `player_hurt` event. One shotgun trigger pull counts as one shot and one hit, even if multiple pellets hit. |
| **Shots missed** | Shots fired − shots hit. |
| **Hit %** | Shots hit ÷ shots fired, across all gun shots. |
| **Inaccurate shots (count)** | Count of shots taken above 34% of the weapon's max movement speed. |
| **Accuracy %** | Shots hit ÷ shots fired during duels. A duel is the 5-second window before a kill or death. |
| **Missed shots per duel** | Shots missed ÷ duels. |
| **Accuracy in won duels** | Shots hit ÷ shots fired by the killer in the 5 seconds before each kill. |
| **Accuracy in lost duels** | Shots hit ÷ shots fired by the victim in the 5 seconds before each death. |
| **Inaccurate shot %** | Shots taken while moving faster than 34% of the weapon's max speed. 34% is where CS2 movement inaccuracy begins. |
| **Inaccurate shots that hit %** | Hits among inaccurate shots ÷ inaccurate shots. |
| **First-shot inaccuracy %** | First shots of a burst taken above the 34% speed threshold. A first shot is the first trigger pull after at least 0.5 s without shooting. |
| **First-shot speed avg** | Average horizontal speed on those first shots, in units/second. |
| **First-shot stopped %** | First shots taken at or below 34% of weapon max speed. |
| **Avg speed (2 s)** | Average horizontal speed in the two seconds before each shot, in units/second. |
| **APM avg** | Discrete inputs (movement, attack, jump, crouch, walk, reload, use, zoom) plus weapon-slot changes, per minute of live round time while alive. |

### Input data and older demos

CS2 stopped networking button state in build 14197 (2026-11-11). Demos recorded
after that patch include full player commands, which is what APM uses. For older
demos, COPE falls back to the networked button state; the UI shows a warning
when this happens. Demo commands are only decoded while the analyzer is
subscribed, so there is no cost when parsing other types of demo.

### Known limitations

- CS2 demos do not network player velocity. Speed is derived from position
  updates between ticks, so speed-based metrics are approximations.
- Shots are not filtered by whether an enemy was visible. Wallbangs and smoke
  spam count as shots.
- Duel accuracy uses the 5-second window before a kill/death instead of exact
  target attribution, and one multi-kill can include the same shot in more than
  one duel.
- Crouching is not treated specially for the movement thresholds.
- Warmup and freeze time are excluded when the demo contains round events.
- APM is an input approximation, not a measurement of meaningful actions.
- Bots have no player commands and may show no APM.

## Project layout

```text
src/
  Cope.Analysis/   Demo parsing and metric calculation (DemoFile.Game.Cs)
  Cope.Api/        ASP.NET Core minimal API + uploaded demo endpoint
  Cope.Web/        Vue 3 + TypeScript frontend
tests/
  Cope.Analysis.Tests/
scripts/
  run.ps1          Build the SPA if needed, then start the API
```

## API

Primary endpoint: `POST /api/analyze` as `multipart/form-data` with one or more
`files` fields. Each field can be a raw demo or a zip/rar/gzip/bzip2/zstd
archive. The response is JSON:

```jsonc
{
  "match": {
    "map": "de_anubis",
    "rounds": 23,
    "scoreCt": 13,
    "scoreT": 10,
    "demoCount": 3,
    "...": "..."
  },
  "players": [
    {
      "name": "player",
      "team": "Mixed",
      "demos": 3,
      "duels": 90,
      "won": 44,
      "winPercent": 48.9,
      "...": "..."
    }
  ],
  "warnings": []
}
```

For scripted single-file uploads, the older raw-body form is still supported:
`POST /api/analyze?fileName=match.dem` with
`Content-Type: application/octet-stream`.

Uploads are written to a per-request temp directory, parsed, and deleted. There
is no persistence layer by design. The API binds to localhost only.

## Inspiration

COPE was inspired by the CS2 demo analysis program shown in HOUNGOUNGAGNE's
video [*Everyone said CS:GO was better, so I checked*](https://www.youtube.com/watch?v=lOjRrB1JeLc).

## License

COPE is source-available under the **PolyForm Noncommercial License 1.0.0**.
You may use, modify and share it for noncommercial purposes. Commercial use
requires a separate license from the copyright holder. See [LICENSE.md](LICENSE.md).
