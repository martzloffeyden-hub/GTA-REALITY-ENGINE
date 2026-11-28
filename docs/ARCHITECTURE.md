# Reality Engine V - architecture

## The problem

Several small mods each tuned one part of the world, but nothing owned the parts that are global: how fast time
passes, how many people and cars are around at 3 am versus at rush hour, what the sky does over the year, how
injuries and wet roads change driving, how the camera behaves on foot, when the radar shows, and when the police
notice speeding. Reality Engine V is that world layer. It is one SHVDN3 script (`RealityEngineV.RealityEngine`) with its
numbers and curves in `RealityRules.cs`. Every system restores the game state when it is switched off or the script
stops.

## Files

| File | Role |
| --- | --- |
| `src/RealityRules.cs` | Pure rules (tested): hour keypoint curve, traffic and pedestrian density, day part labels, rain season, Markov sky chain, marine layer, wind per sky and Santa Ana, injury and bleeding, wetness and grip, road shake, witnessed-speeding timer |
| `src/RealityEngine.cs` | Entry script and subsystems: time, population, weather, body, wet roads, camera, radar, police, HUD/bulletin, keys |
| `tests/RealityTests.cs` | Test bench for `RealityRules` (41 checks) |

## Subsystems and defaults

| Section | What it does | Default |
| --- | --- | --- |
| `[Time]` | A game day lasts 48 min at vanilla speed; `SlowerThanVanilla = 4` stretches it to 3 h 12. Reset to vanilla during missions | on |
| `[Population]` | Traffic and pedestrian density by hour and weekday, floor values `MinTraffic`/`MinPedestrians`, fewer pedestrians in the rain | on |
| `[Weather]` | Southern California climate: a Markov chain over sky states with rain mostly November to March, "June gloom" marine fog lifting about 9:30, Santa Ana winds October to February, a 7 am forecast | on |
| `[Body]` | Health no longer regenerates, limp below a health fraction, bleeding that never kills (floor 5 %) | off |
| `[Driving]` | Grip of the player's vehicle follows wetness (soaked in 30 s of rain, dry in about 4 min) | off |
| `[Camera]` | Handheld camera on foot and road vibration | on |
| `[Hud]` | Immersive radar, shown only in a vehicle, when aiming, wanted, with GPS, or briefly after Z | off |
| `[Police]` | Speeding is only noticed if an officer sees the car above `SpeedKmh` for `WitnessMs` | off |

## Main loop

Each frame the script runs the cheap parts. Density natives only last one frame, so the population system calls
`SET_PED_DENSITY_MULTIPLIER_THIS_FRAME`, `SET_VEHICLE_DENSITY_MULTIPLIER_THIS_FRAME`,
`SET_RANDOM_VEHICLE_DENSITY_MULTIPLIER_THIS_FRAME` and `SET_SCENARIO_PED_DENSITY_MULTIPLIER_THIS_FRAME` every frame
with the values from `RealityRules.TrafficDensity` and `PedDensity`. Weather is changed every
`MinutesBetweenChanges` with `SET_WEATHER_TYPE_OVERTIME_PERSIST` over `TransitionSeconds`, with a back-off when the
game refuses. Slower jobs (stats line, weather decisions) are throttled.

## Key design decisions

- **One owner for the density natives.** Dense Traffic LS copies the hour curve and never calls the density natives
  itself, so two mods never fight over them; this mod owns them.
- **Density curve from keypoints.** `Curve(float[] keypoints, hour)` linearly interpolates (hour, multiplier) points
  built from typical Los Angeles traffic: two weekday rush hours (about 8 h and 17:30), a slow weekend start, empty
  streets at 3 am; it wraps at 24 h. The floors keep the world from emptying completely.
- **Climate as a Markov chain.** The next sky depends on the current one and on the month; rain transitions scale with
  `WetSeason(month)`; fog only comes from the morning marine layer; wind is clamped to GTA's 12 m/s limit.
- **Hand-over flags.** If another script sets `LS_POPULATION_OVERRIDE` (Extreme Weather sets it during a storm) the
  population system stops calling the density natives; if `LS_WEATHER_OVERRIDE` is set, the weather system forgets its
  state and gives the sky and wind back. When the flag drops, the climate model restarts cleanly.
- **Trainer-friendly.** If another mod (a trainer) changes the clock speed, the time system leaves it alone and logs
  `TIME_EXTERNAL`.
- **Everything optional.** Systems that change the player's experience (`[Body]`, `[Driving]`, `[Hud]`, `[Police]`) are
  off by default; time, population, weather and camera are on. Ctrl+J switches everything off at once and restores the
  game.

## Player impact

This mod is a world layer, not an NPC-only restriction, so the enabled-by-default parts do affect the player's game:
slower days, crowd and weather, handheld camera. The opt-in parts that could hurt the player are bounded: bleeding stops
at 5 % health ("bleeding alone does not kill") and a speeding fine is a witnessed-speeding rule, not a punishment
applied without a witness.

## Interop (AppDomain keys)

- Reads `LS_POPULATION_OVERRIDE` (bool): another script owns crowd density for now (set by Extreme Weather).
- Reads `LS_WEATHER_OVERRIDE` (bool): another script owns weather and wind for now (set by Extreme Weather).
- Publishes nothing. The ini notes the key choice: J is free, Shift+J and Ctrl+Shift+J belong to other mods.

## Test bench

`tests/RealityTests.cs` proves the rules: traffic at weekday rush hours (8 h and 17:30) and 3 am floors, the floor is
respected, weekend mornings are calmer, rain empties sidewalks, interpolation and 24 h wrap, labels; winter rain versus
summer, fog only from the marine layer, deterministic roll endpoints, Santa Ana season, wind below the GTA clamp and
storms windier than sun; health fraction (100 hp = dead threshold), bleeding rates and floors; wetness (soaked after
30 s of heavy rain, dry after 4 min), grip floor 50 %, road vibration (none in town, capped); witnessed-speeding timing.

## Limitations

- Weather is a model of one climate; there is no per-region weather.
- The camera and radar systems rely on natives that other mods may also touch; the radar state is re-applied when
  another mod flips it.
- Legacy SHVDN3 only: the Enhanced compile probe fails on the `GTA.Input` namespace.
