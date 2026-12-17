# Unity packages — additional installs

`manifest.json` only contains packages from Unity's default registry. The Photon
Fusion and PlayFab SDKs are vendored in the project (`Assets/Photon`,
`Assets/PlayFabSDK`), so a fresh clone needs no manual package import.

## Photon Fusion 2.1

The Fusion 2.1.4 SDK is already imported under `Assets/Photon`. The App ID from
the Photon dashboard lives in `Assets/_Project/Data/network.json`; the editor
hook `ChaosDoom.Editor.FusionSetup` writes it into
`Assets/Photon/Fusion/Resources/PhotonAppSettings.asset`. Run
**Chaos Doom → Apply Fusion App ID** after changing it.

To update the SDK later:

1. Back up the project and delete the `Assets/Photon` folder.
2. Download the latest stable Fusion 2.1 SDK from the
   [SDK download page](https://doc.photonengine.com/fusion/current/getting-started/sdk-download)
   (the direct download requires the Photon login) and import the
   `.unitypackage`.
3. Restore `NetworkProjectConfig.fusion` and `PhotonAppSettings.asset` from
   source control, or re-run the App ID menu item.
4. Keep **Project Settings → Editor → Asset Serialization** on **Force Text**,
   as Fusion requires.

Fusion is the only netcode dependency. `ChaosDoom.Core` must never reference it;
the gameplay simulation runs headless in tests without Fusion installed.

## Running a networked match

`ChaosDoom.Networking.FusionMatchSession` starts automatically when
`Assets/_Project/Data/network.json` has `"mode": "host"` or `"mode": "client"`.
Two editors or a standalone client can join the same `sessionName`.

Command-line overrides are useful for headless runs:

```powershell
# host (or -chaosServer for a headless authority with no local player)
Unity.exe -projectPath game -chaosMode host -chaosSession playtest-1

# client
Unity.exe -projectPath game -chaosMode client -chaosSession playtest-1
```

`-chaosHost`, `-chaosServer`, and `-chaosClient` are shorthand for the mode
triple. The host is authoritative; clients send input at 30 Hz and render 20 Hz
snapshots. Leave the mode set to `offline` for the normal single-player bot
match.

## Server build

`ChaosDoom.Editor.BuildScript.BuildWindows` builds a standalone player and
creates `Assets/_Project/Scenes/Boot.unity` on first run:

```powershell
Unity.exe -batchmode -nographics -projectPath game `
  -executeMethod ChaosDoom.Editor.BuildScript.BuildWindows -logFile build.log
```

Run the output as a headless authority; it uses Fusion `GameMode.Server` with no
local player, camera, or HUD:

```powershell
.\Builds\Windows\ChaosDoom.exe -batchmode -nographics `
  -chaosMode server -chaosSession playtest-1 -logFile host.log
```

This two-process path has been verified against the live Photon cloud. Linux
and Linux Server builds for PlayFab Multiplayer Servers are the remaining
deployment step; see `docs/08` §11.

## PlayFab

The PlayFab Unity SDK 2.244 is vendored under `Assets/PlayFabSDK`. The title ID
(`1D1E91`) is in `Assets/_Project/Data/network.json` and is read by
`PlayFabSession` at boot.

New PlayFab titles reject client account creation by default. In Game Manager
open **Settings → API Features** and enable **Allow client to create new
accounts** (or pre-create the player) before custom-ID login succeeds. The
`PlayFabSession` login is non-blocking, so the offline match still runs when the
backend is unavailable.

Never ship a PlayFab developer secret key. Server-only APIs belong on Azure
Functions with the secret stored in Key Vault.

## Server build

Fusion headless builds are planned for the same project with the `UNITY_SERVER`
define and the `DedicatedServer` build target; the session adapter already runs
in `-batchmode -nographics`. See `docs/08` §11.
