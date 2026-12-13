# HP2 Redrive
**Need for Speed: Hot Pursuit 2 (EU) – longer tracks, sharper picture**

A data-only mod for the PC recompilation **speed.exe (hp2recomp)**.

> **Works only with speed.exe.** Not for a real PS2 or PCSX2: the extended tracks need more memory than the original console has.
>
> Tested with speed.exe 0.17 (SHA1 `99F1044F203A0ECF453EF93386FFEC628FACA5A0`).

## What it is
- The original game with four longer sprint tracks and sharper textures.
- Light, fog, shadows and colours are the developers' own. We tried our own versions of all four and went back each time: they had tuned them for every track and weather, and they were right.
- The program (`SLES_507.31`) is untouched. Only game data changes.

## Install (recommended)
You need speed.exe with the game installed from the **European disc** (SLES-50731).

1. Download **`HP2-Redrive-v1.0.zip`** (79 MB) from the **Releases** page.
2. Unzip it **into your game folder** – the folder with `speed.exe` and `data`. Nothing is overwritten.
3. Double-click **`HP2 Redrive - Install.bat`**. If Windows asks, choose *Run* (or *More info → Run anyway*).
4. Start speed.exe. Done.

The installer first checks that every file it changes is the untouched original from the European disc; if not, it changes nothing and says which file differs. It backs up the originals to `HP2-Redrive-backup`, writes the new files and checks each one. Settings and save games are not touched.
To remove the mod, double-click **`HP2 Redrive - Uninstall.bat`**. Full guide: `INSTALL.txt` in the ZIP.

After reinstalling or repairing the game with speed.exe, run the installer again.

## Alternative: patched disc image
For a finished ISO instead (e.g. for a fresh install):
1. You need **Need for Speed - Hot Pursuit 2 (Europe) (En,Fr,De,Es,It,Sv).iso**

   | | |
   |---|---|
   | Size | 3,121,184,768 bytes |
   | MD5 | `B22226A880D981339A59B3FEE595A086` |
   | SHA1 | `232176BD646196156D0621C99E0D29A5F0CD32EC` |

2. Download `HP2-Redrive-EU.hp2patch` (262 MB) and `apply-patch.ps1` from the **Releases** page into one folder and run in PowerShell:
   ```powershell
   powershell -ExecutionPolicy Bypass -File apply-patch.ps1 -Source "<original.iso>" -Target "HP2-Redrive-EU.iso"
   ```
   The script checks the original before patching and the result afterwards. The original is only read, never changed.
3. Install `HP2-Redrive-EU.iso` with speed.exe as usual. Result: 3,521,869,824 bytes, MD5 `888AF5E9CE39C0EC1DCC9BD5005BC8F0`.

## What changed

### 1. Longer tracks (both directions, I and II)
| Track | Length |
|---|---|
| Rocky Canyons | 8.5 → **15.0 km** |
| Autumn Crossing | 17.7 → **20.3 km** |
| Tropical Circuit | 21.3 → **22.0 km** |
| Mediterranean Paradise | 15.2 → **15.3 km** (start 130 m back, finish behind the jump bridge) |

![Track select: Tropical Circuit, 22.0 km, with the new map (German menu)](img/track_select_tropical_circuit.jpg)

- *Why:* the sprints are short cut-outs of a larger world. The missing roads already exist in the circuits of the same region, at the same position, so the joins have no seams.
- Rebuilt to match: opponent lines, traffic, police (radar cars, roadblocks), barriers, menu and HUD maps, track lengths. Real shortcuts stay open.
- Career target times follow the measured driving time (plus 5 s).

### 2. Sharper textures – same colours, more detail
- **Road asphalt:** 256×256 from a real road scan (CC0, Poly Haven), matched to the original colour and brightness. The old 128 px asphalt turned to mush at today's resolutions.

  ![Road asphalt before and after (Mediterranean Paradise): original texture, HP2 Redrive road scan](img/asphalt_before_after.png)
- **Wooden bridges, ramps, paving, dirt paths:** the original texture enlarged 2× (Lanczos). These are the surfaces you see up close.
- **Sky:** seams in the dome closed, cloud bands twice as wide and high, less banding.
- **Distant mountains:** 2× upscaled. Colours original.

Grass, ground and trees stay original on purpose: enlarging them caused visible jumps within a region.

### 3. Small things
- **Car reflections** come from each track's own sky, so a sunset reflects a sunset.
- **Autumn trees:** brightness matched between tree types.
- **HUD map:** start/finish bars half as long. They were wider than the road.

## What stays original – on purpose
- **Fog:** density, distance and colour. The thin blue haze is correct: a thin veil of air in front of distant ground is blue, whatever the sky looks like.
- **Shadows:** the bluish tint is baked in by hand, different for every region and weather. Shadows get no sun, only light from the sky.
- **Suns, lightning, opponent AI.** The catch-up switch works as designed; speed.exe *Options → Extras → Disable Catchup* (`no_catchup=1`) turns rubber-banding off.

## Notes for the speed.exe author
- **Memory:** the extended tracks need more than the original 32 MB budget leaves; it works because speed.exe keeps frame buffers outside the PS2 RAM. At least 0.3 MB stays free on every track (tightest: Rocky II and Autumn). On a real PS2 or in PCSX2 Rocky is about 0.6 MB short.
- **Rocky I/II:** all world sections were renumbered to 100+, because at `draw_distance >= 200` speed.exe appends sections 0–89. If that logic changes, Rocky is the track to check.
- **Game quirks that need a program change:** a "II" track shows the length of the "I" track in the menu; both directions share one HUD map bar angle; Challenge "II" loads the forward data file of the day weather.
- **Changed archive entries:** `TRACKB*`, `TEX*TRACK` / `TEX*LOCATION`, `GLOBALB` (track table, lengths, map window), `FRONTB` (menu maps, target times), `INGAMEB` (start-line texture).

## Patch format
`HP2PATCH1` header, length + SHA1 of the original, length + SHA1 of the result, then gzip-compressed blocks (`int64` position, `int32` length, data), terminated by `-1`. `apply-patch.ps1` is the complete reader (plain PowerShell 5.1, no extra tools).
