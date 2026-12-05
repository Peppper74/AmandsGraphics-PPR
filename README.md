# Amands's Graphics — SPT 5.0 port

Cinematic post-processing for SPT 5.0 (Escape from Tarkov 1.3.5.x, BepInEx 6 IL2CPP, Unity 6).

This branch is the SPT 5.0 port. The original 1.7.0 build for SPT 4.1 stays in the git history
(`5ad9299`) and in the `v1.7.0` tag.

In 1.3.5 the client dropped Unity Post Processing v2 and the old Prism/HBAO/FastBlur components;
everything here is rebuilt on BSG's own `RenderStack`.

## Install

1. SPT 5.0 with BepInEx 6 (6.0.0-be.6x) installed.
2. Copy `AmandsGraphics.dll` to `BepInEx/plugins/AmandsGraphics/`.
3. Start the game, enter a raid, press **Insert** to toggle the graphics mode.

The config file is created at `BepInEx/config/com.Amanda.Graphics.cfg`. Every setting can also be
edited in game through Configuration Manager (F12) and applies live.

## Features

| Feature | Config section | Notes |
|---|---|---|
| Graphics mode toggle | `[AmandsGraphics] Toggle key` | master switch, default `Insert` |
| Motion blur | `[AmandsGraphics] MotionBlur` | `MotionBlur` effect on the FPS camera |
| Surround DOF | `[Depth of field] SurroundDOF` | only while aiming through an optic (zoom threshold, scope weight), focus on the aim raycast |
| Static DOF | `[Depth of field] Enabled` | always-on depth of field with lens settings |
| Bloom / Sharpen / Tonemapping / Vintage | `[Post effects]` | RenderStack image effects |
| HBAO | `[HBAO]` | `HbaoFeature`, strength configurable |
| Night vision | `[NVG]` | noise intensity, overall brightness, noise on/off |
| Painkiller colour | `[Effects] Painkiller` | keeps colour while under painkillers (`Desaturate.HealthDesaturate`) |
| Pain | `[Effects] Pain` | suppresses the damage radial blur |
| Fog / MysticalGlow | `[World]` | `LevelSettings.ZeroLevel` and ambient `SkyColor` |
| Flashlight | `[Flashlight]` | range/intensity override for tactical lights |

## Not ported

- **Optic DOF** — the optic camera has no `DepthOfField` effect; creating one requires constructing an
  `ImageEffectContext` inside the live render stack. Not worth the crash risk for one effect.
- **UI DOF** — the vanilla `InventoryBlur` is animated by the client every frame and is already on.
- **MBOIT_Scattering** — the component is dead in 1.3.5; fog is covered by `LevelSettings.ZeroLevel`.

## Build

Targets `net10.0` and references the game's own interop assemblies — no NuGet packages.

```bash
dotnet build AmandsGraphics/AmandsGraphics.csproj -c Release -p:SkipDeploy=true   # game running
dotnet build AmandsGraphics/AmandsGraphics.csproj -c Release                      # game closed: also deploys
```

`-p:SPTPath=D:\...` if the install is not at `E:\EscapeFromTarkov`.
See `PORTING-SPT5.md` for the measured API surface behind the port.
