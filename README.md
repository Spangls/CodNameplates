# CodNameplates

Client-side BepInEx plugin for **SPT 5.x (IL2CPP)** that adds arcade-tactical, MW 2019-style overhead nameplates and diamond markers with cone-to-cylinder line-of-sight detection.

## Features

- **Dual-zone cone-to-cylinder detection**
  - **Outer zone:** detects core body parts (head, neck, chest, stomach, pelvis) after a configurable reveal delay.
  - **Inner narrow zone:** detects any visible body part including limbs with an independent (default instant) reveal delay.
  - Past the configured world-space max radius, each cone caps into a fixed-radius cylinder so low-magnification optics do not gain an unfair scanning advantage over magnified scopes.
  - Setting a cone angle to `180°` switches that zone to a pure cylinder starting directly from the camera.
- **Separate hipfire and ADS profiles:** independent max distances and outer/inner cone angles for hipfire and aiming down sights.
- **Long-range ADS detection:** optional narrow cone/cylinder mode beyond standard ADS distance for distant targets while aiming down sights, with its own reveal delay.
- **Fade-in / fade-out with frozen last-known position:** nameplates fade out smoothly at the last visible world position so they never track targets through walls.
- **MW 2019 visual style:** crisp 2D screen-space rendering (`Bahnschrift` with OS font fallback), subtle feathered dark backing gradient, drop shadow/outline, and selectable marker icon (`DiamondBelow`, `DiamondLeft`, `DotBelow`, `None`).
- **Display modes:** switch between `NameAndIcon`, `NameOnly`, or `IconOnly`.
- **Prone anchor options:** standing and crouching targets always anchor above the head; prone targets can anchor at `BodyCenter`, `Head`, or `Shoulders`.
- **PiP optic projection support:** projects targets through the active magnified optic camera inside the lens bounds without duplicate rendering.
- **Per-role color configuration:** separate colors for bosses, guards, elite AI, PMC factions, regular AI, and teammates.
- **Optional debug cone overlay:** renders active outer, inner, and long-range detection rings on screen for tuning.
- **Foliage occlusion toggle:** choose whether foliage blocks line-of-sight checks.

## Requirements

- SPT 5.x (IL2CPP) launched at least once so `BepInEx\interop` assemblies are generated
- .NET 10 SDK (to build from source)

## Build & Install

```powershell
dotnet build -c Release -p:GameDir="D:\SPT_5"
```

The build automatically copies `CodNameplates.dll` into:

```text
<your SPT root folder>\BepInEx\plugins\CodNameplates\CodNameplates.dll
```

You can also place the path in a local `GameDir.user.props` file (gitignored).

## Configuration

All options are exposed in-game via the **F12** Configuration Manager:

1. **General** — enable toggle, hotkey, hipfire/ADS max distances, foliage occlusion, optional PMC hiding on regular-AI runs.
2. **Detection Cones & Cylinders** — separate hipfire/ADS outer and inner angles, max cylinder radii, debug cone overlay.
3. **Long-Range Sniper ADS** — enable toggle, max distance, narrow cone angle, direct-aim radius, reveal delay.
4. **Timers** — core reveal delay, inner reveal delay, fade-in and fade-out durations.
5. **Visual Style (MW 2019)** — display mode, icon style, prone anchor mode, font size, resolution scaling, vertical offset, backing gradient, opacity, distance suffix, uppercase toggle.
6. **Bot Colors** — customizable colors for bosses, guards, elite AI, PMC factions, regular AI, and teammates.

## License

MIT — see [LICENSE](LICENSE).
