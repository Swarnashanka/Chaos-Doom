# Agent Instructions — Chaos Doom

For any game-development task, load the `router` skill first and follow the skill it points to.

## Project context

- Unity 6000.6.12f1 project: `game/`
- Engine-independent gameplay rules (UPM package): `packages/com.chaosdoom.core/`
- .NET core tests: `tests/ChaosDoom.Core.Tests/`
- Unity EditMode and PlayMode tests: `game/Assets/_Project/Tests/`
- Art source, Blender/Python generators and exports: `game/ArtSource/`
- Published WebGL build: `docs/play/`
- Android APK output: `game/Builds/Android/ChaosDoom.apk` (gitignored)

The project skill set lives in `.agents/skills/` and is tracked by `skills-lock.json`.
It was installed from `gamedev-skills/awesome-gamedev-agent-skills` for OpenCode,
Codex and GitHub Copilot. Use the `router` skill to pick the right one; update the
set with `npx skills update` rather than editing vendored skill files by hand.
