# Content catalogs

These JSON files are the machine-readable projection of the design docs. They
feed the server validation tool, the content tests, and the generated balance
report.

| File | Canonical doc |
|---|---|
| `heroes.json` | `docs/03_Hero_Designs.md` |
| `abilities.json` | `docs/03_Hero_Designs.md`, `docs/10_Data_Appendix.md` §4.1.1 |
| `weapons.json` | `docs/02_Combat_Weapons.md` |
| `maps.json` | `docs/05_Maps_And_Modes.md` |
| `modes.json` | `docs/05_Maps_And_Modes.md` |
| `ranks.json` | `docs/06_Progression_Economy_Monetization.md` |

## Rules

- The docs are the design source of truth; these files must not drift. If a
  value changes, change the doc and the catalog together.
- Content IDs are immutable after release. Add new entries; deprecate old ones.
- These are **tuning targets**, not shipped balance. Every number must be
  validated through playtests and telemetry.
- `dotnet test` validates structure, counts, role distribution, ranges, and rank
  continuity. It does not validate fun.
- Every hero has exactly one Ability1, Ability2, and Ultimate in
  `abilities.json`. `runtimeReady: true` means the server can execute the design
  as written; `runtimeReady: false` must include a `notes` field naming the
  missing system. Both kinds are loaded by the Unity bootstrap, with
  design-only entries casting their documented approximation.

## Workflow

```powershell
# 1. Edit the catalog
# 2. Re-run the content tests
dotnet test tests/ChaosDoom.Core.Tests/ChaosDoom.Core.Tests.csproj

# 3. Regenerate the balance report
dotnet run --project tools/BalanceReport
```

Unity-specific authoring lives in `Assets/_Project/Scripts/Data` as
ScriptableObjects. A build step exports those assets to the same JSON shape so
client and server share one balance catalog.
