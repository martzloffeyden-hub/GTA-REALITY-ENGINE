<p align="center"><img src="docs/media/banner.png" alt="Reality Engine V - World realism layer: day length, crowds by hour, Southern California weather" width="100%"></p>

<p align="center">
  <a href="https://github.com/martzloffeyden-hub/GTA-REALITY-ENGINE/releases/latest"><img alt="download" src="https://img.shields.io/badge/download-v1.0.0-FFC24D?style=for-the-badge&labelColor=0B1220"></a>
  <a href="#status"><img alt="status" src="https://img.shields.io/badge/status-field--tested-7CFFB2?style=for-the-badge&labelColor=0B1220"></a>
  <img alt="tests" src="https://img.shields.io/badge/tests-41%20checks-7CFFB2?style=for-the-badge&labelColor=0B1220">
  <img alt="warnings" src="https://img.shields.io/badge/warnings-0-7CFFB2?style=for-the-badge&labelColor=0B1220">
  <img alt="GTA V" src="https://img.shields.io/badge/GTA%20V-Legacy-E8F1FF?style=for-the-badge&labelColor=0B1220">
  <a href="#compatibility"><img alt="Enhanced" src="https://img.shields.io/badge/Enhanced-not%20yet-5A6478?style=for-the-badge&labelColor=0B1220"></a>
  <a href="LICENSE"><img alt="license" src="https://img.shields.io/badge/license-MIT-E8F1FF?style=for-the-badge&labelColor=0B1220"></a>
</p>

<p align="center">
  <a href="https://github.com/martzloffeyden-hub/GTA-REALITY-ENGINE/releases/latest"><b>Download</b></a> &nbsp;·&nbsp; <a href="#install">Install</a> &nbsp;·&nbsp; <a href="#controls">Controls</a> &nbsp;·&nbsp; <a href="#configuration">Configuration</a> &nbsp;·&nbsp; <a href="docs/ARCHITECTURE.md">Architecture</a> &nbsp;·&nbsp; <a href="https://github.com/martzloffeyden-hub/LOS-SANTOS-ATELIER">Workshop mods in Los Santos Atelier</a>
</p>

---

**Reality Engine V** · Stretches the GTA day, fills and empties the streets by hour and weekday, and runs a Southern California climate (winter rain, June gloom fog, Santa Ana winds). Optional layers add injuries, wet-road grip, a handheld camera, an immersive radar and police that must see you speeding.

## Highlights

- Owns the density natives with an hour-by-weekday traffic and pedestrian curve built from Los Angeles patterns
- Slower day (default 4x, a 3 h 12 min day) that resets to vanilla during missions
- Markov-chain weather with a rain season, marine layer fog, smog and Santa Ana winds
- Hands over crowd and weather to Extreme Weather during a storm through two AppDomain flags
- Opt-in injuries, wet roads, immersive radar and witnessed speeding
- Ctrl+J switches everything off and restores the original game

## Status

> [!NOTE]
> **Field-tested.** Played in the project owner's game (GTA V Legacy) across several sessions. RealityEngineV.log has 73 lines over 2026-11-14 to 2026-11-16: 8 loads, 52 periodic STATS lines, 10 sky changes and 3 weather back-offs; no errors.

## Install

**1. Script-mod basics** (GTA V Legacy, story mode):

|  | Version |  |
|---|---|---|
| ScriptHookV | matching your game build | [link](http://www.dev-c.com/gtav/scripthookv/) |
| ScriptHookVDotNet 3 | 3.7.0 nightly (built against nightly.188) | [link](https://github.com/scripthookvdotnet/scripthookvdotnet-nightly/releases) |
| Extreme Weather *(optional)* | optional, sets the hand-over flags |  |

**2. [Download Reality Engine V](https://github.com/martzloffeyden-hub/GTA-REALITY-ENGINE/releases/latest)** (`GTA-REALITY-ENGINE-v1.0.0.zip`), right-click the zip → *Properties* → *Unblock*, then copy its `scripts` folder into your GTA V folder. It adds:

```
scripts/RealityEngineV.dll
scripts/RealityEngineV.ini
```

**3. Play.** Load story mode and press <kbd>J</kbd> to bulletin: time, weather, crowd, injury.

Uninstall: delete those files (or run `scripts\uninstall.ps1 -GameDir "<GTA V>"` from a clone, which moves them aside). Your existing `.ini` is never overwritten by `scripts\install.ps1`.

> [!WARNING]
> Single-player only. Never load script mods in GTA Online.

## Controls

| Keys | Action |
|---|---|
| <kbd>J</kbd> | Bulletin: time, weather, crowd, injury |
| <kbd>Ctrl</kbd>+<kbd>J</kbd> | Switch everything off / on (the original game is restored) |
| <kbd>Z</kbd> | Show the radar briefly when the immersive radar is enabled |

## How it works

RealityRules holds all the curves and models and is unit tested. The script calls the four density multiplier natives every frame with values from the hour/weekday/rain curves, changes the weather every few minutes through SET_WEATHER_TYPE_OVERTIME_PERSIST following a month-dependent Markov chain, scales the game clock, and runs the optional body, driving, camera, radar and police subsystems. It reads LS_POPULATION_OVERRIDE and LS_WEATHER_OVERRIDE to step aside when another script owns those systems.

The full design (main loop, engine facts it relies on, decisions and their reasons) is in **[docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)**.

## Works with the rest of the Atelier

Mods in [Los Santos Atelier](https://github.com/martzloffeyden-hub/LOS-SANTOS-ATELIER) never reference each other: they share values through `AppDomain.CurrentDomain.SetData/GetData`. Each one runs fine alone; together they react to each other.

|  | Key | Type / source | Meaning |
|---|---|---|---|
| reads | `LS_POPULATION_OVERRIDE` | from Extreme Weather | When true, another script owns crowd density: this mod stops calling the density natives |
| reads | `LS_WEATHER_OVERRIDE` | from Extreme Weather | When true, another script owns weather and wind: this mod gives them back |

**Player safety.** Body, wet-road, radar and police systems are off by default. Bleeding stops at 5 % health so it cannot kill, and a speeding record needs an officer who sees the car.

## Configuration

Everything lives in `scripts/RealityEngineV.ini` (created by the zip, commented in English, never overwritten by the installer).

<details><summary>All 34 settings</summary>

| Key | Default | Meaning |
|---|---|---|
| `[General]` `Enabled` | `true` | Enabled |
| `[General]` `Notifications` | `true` | Notifications |
| `[Time]` `Enabled` | `true` | A GTA day lasts 48 min. 4 = 3 h 12: 13-minute sunsets. 1 = original speed. Reset to 1 during missions. |
| `[Time]` `SlowerThanVanilla` | `4` | Slower than vanilla |
| `[Population]` `Enabled` | `true` | Crowd and traffic by hour and day (2 rush hours on weekdays, empty streets at 3 am, pedestrians going home when it rains). Also gains FPS at night. |
| `[Population]` `MinTraffic` | `0.15` | Min traffic |
| `[Population]` `MinPedestrians` | `0.06` | Min pedestrians |
| `[Weather]` `Enabled` | `true` | Southern California climate: rain mostly from November to March, smog, winds. |
| `[Weather]` `MinutesBetweenChanges` | `14` | Minutes between changes |
| `[Weather]` `TransitionSeconds` | `90` | Transition seconds |
| `[Weather]` `MorningMarineLayer` | `true` | "June gloom": coastal fog at dawn that lifts around 9:30 |
| `[Weather]` `SantaAnaWinds` | `true` | Dry Santa Ana winds (Oct.-Feb.): InfernoPulse spreads fire with the wind |
| `[Weather]` `MorningForecast` | `true` | Weather bulletin at 7 am |
| `[Body]` `Enabled` | `false` | 0 = health no longer regenerates by itself (medkit, ambulance, hospital) |
| `[Body]` `HealthRegenMultiplier` | `0.0` | Health regen multiplier |
| `[Body]` `LimpBelowHealth` | `0.45` | Health fraction: below it, limping (no sprint or jump) |
| `[Body]` `NoSprintWhenLimping` | `true` | No sprint when limping |
| `[Body]` `BleedBelowHealth` | `0.30` | Below it: slow bleeding, desaturated vision |
| `[Body]` `BleedHpPerMinute` | `6` | Bleed hp per minute |
| `[Body]` `BleedStopsAtHealth` | `0.05` | Bleeding alone does not kill: it stops at 5 % health |
| `[Body]` `InjuredVision` | `true` | Injured vision |
| `[Driving]` `WetRoads` | `false` | Grip of the player's vehicle depending on water on the road (dries in ~4 min) |
| `[Driving]` `GripOnSoakedRoad` | `0.82` | Grip on soaked road |
| `[Camera]` `Enabled` | `true` | Handheld camera on foot (not in first person) and road vibrations |
| `[Camera]` `HandheldOnFoot` | `0.12` | Handheld on foot |
| `[Camera]` `RoadVibrationMax` | `0.35` | Road vibration max |
| `[Hud]` `ImmersiveRadar` | `false` | Mini-map visible only in a vehicle, when aiming, wanted, GPS active or for PeekSeconds after the Z key (info). |
| `[Hud]` `PeekSeconds` | `7` | Peek seconds |
| `[Police]` `WitnessedSpeeding` | `false` | Replaces SpeedWanted: a police officer must SEE you above SpeedKmh. |
| `[Police]` `SpeedKmh` | `125` | Speed kmh |
| `[Police]` `WitnessRadiusMeters` | `60` | Witness radius meters |
| `[Police]` `WitnessMs` | `1200` | Witness ms |
| `[Keys]` `Toggle` | `Control+J` | J is free: InfernoPulse only reacts to Shift+J, FuelShock only to Ctrl+Shift+J. Format: J, F2, Control+J, Shift+J... (one or two keys are enough) |
| `[Keys]` `Bulletin` | `J` | Bulletin |

</details>

INI key names are kept from the original release so existing configurations keep working.

## Compatibility

|  |  |
|---|---|
| GTA V Legacy | supported (built and checked against game build 1.0.3889) |
| ScriptHookVDotNet | 3.7.0 nightly (built against nightly.188) |
| GTA V Enhanced | not yet: namespace GTA.Input missing (compile probe against ScriptHookVDotNet Enhanced 3.9.0) |

Every PC owner of GTA V Enhanced also owns GTA V Legacy (Steam, Epic and Rockstar Launcher list both), which is where the script-mod ecosystem lives.

## Build from source

```powershell
.\scripts\build.ps1 -GameDir "C:\Path\To\Grand Theft Auto V"
.\scripts\install.ps1 -GameDir "C:\Path\To\Grand Theft Auto V"
```

The build uses the .NET Framework 4 compiler that ships with Windows, treats every warning as an error, runs the test benches, checks the script entry points by reflection and writes `build\BUILD_REPORT.txt` with SHA-256 hashes. The game folder is only read, for compile-time references. Add `-ShvdnEnhancedDir <folder>` to probe the API against ScriptHookVDotNet Enhanced.

**Test bench:** 41 automated checks in `tests/RealityTests.cs` - RealityRules: density curves and floors, interpolation and wrap, rain season and sky chain, marine layer, wind and Santa Ana, injury and bleeding, wetness and grip, road shake, witnessed speeding.

## Limitations

- One climate model for the whole map
- Radar and camera natives can conflict with other mods; the radar state is re-applied when flipped
- Legacy SHVDN3 only (Enhanced compile fails on GTA.Input)
- Default-on parts change the player's game (slower days, crowds, weather, handheld camera)

## Roadmap

- More regional weather variety
- Enhanced SHVDN input support

## Credits

Concept, game design, rules and in-game testing by **[martzloffeyden-hub](https://github.com/martzloffeyden-hub)**. Code, test benches and documentation written with **[Claude](https://www.anthropic.com/claude)** (Anthropic) in Claude Code, as an AI pair-programmer. Decisions that shaped this mod:

- The project owner wanted one mod to own population density with a time-of-day curve, so other mods copy the curve instead of calling the natives
- The project owner asked for hand-over flags so Extreme Weather can take the sky and the crowd during storms
- The project owner chose keys that do not clash with InfernoPulse (Shift+J) and FuelShock (Ctrl+Shift+J)

Part of **[Los Santos Atelier](https://github.com/martzloffeyden-hub/LOS-SANTOS-ATELIER)**, an ecosystem of GTA V mods built by one player and Claude.

## Legal

Reality Engine V is an independent, non-commercial fan project. It is not affiliated with or endorsed by Rockstar Games or Take-Two Interactive. *Grand Theft Auto* and *GTA V* are trademarks of Take-Two Interactive. This repository contains no game files; the mod uses the game you own at runtime. Code is released under the [MIT License](LICENSE).
