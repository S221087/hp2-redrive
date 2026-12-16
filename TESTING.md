# Redrive texture memory test

This branch builds two test cases for the PC port's 32 MiB memory work. Both run against a local installation of [Redrive v1.0](https://github.com/Saryx22/NFS-HP2-Redrive/releases/tag/v1.0). The default build creates a new, independent `data` folder. The source installation, saves and settings stay untouched.

## Build the test data

1. Install Redrive v1.0 over the European or US game data. Check that the normal game loads a race before testing.
2. Check out the `upscaled-textures` branch or [download the branch ZIP](https://github.com/Saryx22/NFS-HP2-Redrive/archive/refs/heads/upscaled-textures.zip) and extract it. Allow about 3.2 GiB of free space per profile.
3. Open Windows PowerShell 5.1 or PowerShell 7 in the folder containing `Build-Test.ps1`. Replace the example path with the folder that contains your installed `data` directory.

```powershell
.\Build-Test.ps1 -Game 'D:\Games\Redrive' -Profile Full
.\Build-Test.ps1 -Game 'D:\Games\Redrive' -Profile Limit1024
```

Each command creates a separate folder next to the script, named `Redrive-Stress-Full` or `Redrive-Stress-Limit1024`. Use `-Output 'D:\Tests\MyNewFolder'` for a different destination. Existing destinations are refused. To generate only the 61 changed files under `data`, add `-OverlayOnly` and use the result on a **disposable copy** of Redrive v1.0.

4. Put your development build of the port and its runtime files alongside the new `data` folder. Use the same build and settings for both profiles. No executable, save files or personal configuration are copied by the builder.
5. Keep the original Redrive v1.0 installation for the baseline run. Switch between the separate folders to repeat or stop the test.

## What to measure

Start with **Autumn Crossing I** in daylight, one player, original draw distance. Run the same race on v1.0, Limit1024 and Full. Then try **Coastal Parklands** for a larger increase. Return to the menu, reload the race and switch tracks to check that memory is released. Compare peak allocations, available heap, loader errors and missing or scrambled textures in the logs and on screen. Check the road surface, cutout trees, distant mountains, sky and HUD map.

| Profile | Resized entries | Autumn Crossing I | Coastal Parklands |
| --- | ---: | ---: | ---: |
| Redrive v1.0 baseline | 0 | +0 MiB | +0 MiB |
| Limit1024 | 562 | +5.33 MiB | +5.43 MiB |
| Full | 610 | +6.83 MiB | +6.93 MiB |

Figures are the **increase in the two track archives** relative to Redrive v1.0. Both profiles also add 384 bytes to the global start-line graphic. Actual RAM usage depends on the port. The builder does not modify memory limits or enable the bypass.

**Full** doubles width and height for all 609 changed track texture entries plus the global start-line graphic. A 256 × 256 road texture becomes 512 × 512. Across all 30 track variants, some images are reused. The total on-disk increase is 167,007,360 bytes.

**Limit1024** leaves the 48 previously 1024-pixel-wide backdrops at their Redrive v1.0 size. All other changes match Full. The total increase is 99,374,208 bytes. This is a useful comparison if the renderer has trouble with 2048-pixel-wide textures. The two profiles differ in both maximum image width and memory demand, so a failed load alone does not identify the cause.

## Reproducibility

- [Selection](texture-test/selection.txt) lists the relative file, input SHA-256 and texture names identified by comparing Redrive v1.0 with the original game data. This includes palette changes, sky reflections, the six updated HUD maps and the start-line marker.
- [Builder](texture-test/TextureBuilder.cs) uses a sharpened cubic filter on the installed textures, keeps the original palettes and alpha coverage, and writes the new top level in the appropriate pixel layout. Existing mip levels become the lower levels. Single-level textures stay single-level. This is a resampling test with no external texture downloads.
- [Hashes](texture-test/checksums.txt) lists each output path followed by SHA-256 for Full and Limit1024. The builder checks source and result hashes and writes a per-file `texture-report.csv`.
- Both profiles passed offline structure, pixel and checksum checks. In-game rendering and the memory bypass still need testing on the development build.
