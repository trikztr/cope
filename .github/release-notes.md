COPE — Counter-Strike 2 demo intelligence, locally.

Upload your own CS2 demos and get a sortable breakdown of aim, duel and movement performance. No accounts, no database, no remote uploads. Demos are parsed on your machine and deleted afterward.

## Highlights

- Analyze raw `.dem` files or archives: `.zip`, `.rar`, `.gz`, `.bz2`, `.zst`
- HLTV multi-demo RARs are supported
- Aggregate multiple demos by Steam ID for a larger sample size
- Sort and filter by team or player
- Choose which stat columns are visible
- Export CSV using the current filters, sorting and visible columns
- Team A/B labels with optional hiding once one team and one player are selected
- Archive-bomb protections: entry limits, size caps, compression-ratio checks and bounded extraction
- Full input-command APM for demos recorded after 2026-11-11, with a fallback for older demos

## Stats

- Duels, duels won, duel win %
- Shots fired / hit / missed, hit %
- Inaccurate shots, inaccurate %, inaccurate-shot hit %
- Accuracy, accuracy in won duels, accuracy in lost duels
- Missed shots per duel
- First-shot inaccuracy, first-shot speed, first-shot stopped %
- Average speed over 2 seconds
- APM average

## Run it

The attached Windows x64 build is self-contained. Extract the ZIP, then run `Run COPE.cmd` or `Cope.Api.exe`.

Open:

```text
http://localhost:5199
```

The server binds to localhost only. No separate .NET runtime is required.

## Notes

- CS2 does not network player velocity; speed-based metrics are derived from position updates and are approximate.
- Shots are not filtered by enemy visibility, so wallbangs and smoke spam count as shots.
- Duel accuracy uses a 5-second window before each kill/death.
- RAR extraction uses the bundled 7-Zip native library.
- Multi-volume and password-protected RAR archives are not supported.

## License

Source-available under the PolyForm Noncommercial License 1.0.0. Commercial use requires a separate license. See `LICENSE.md`.
