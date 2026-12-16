# Windows PowerShell 5.1 / PowerShell 7. Only writes to a new output directory.
[CmdletBinding()]
param(
    [Parameter(Position=0)][string]$Game,
    [ValidateSet('Full','Limit1024')][string]$Profile = 'Full',
    [string]$Output,
    [switch]$OverlayOnly
)
$ErrorActionPreference = 'Stop'
if (!$Game) { $Game = (Read-Host 'Folder with Redrive v1.0 installed (contains data)').Trim('"') }
if (!$Game) { throw 'Enter the path to the Redrive installation.' }
$inputRoot = (Get-Item -LiteralPath (Join-Path $Game 'data') -Force).FullName
if (!$Output) { $Output = Join-Path (Split-Path -Parent $PSScriptRoot) "Redrive-Stress-$Profile" }
$target = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Output)
if (Test-Path -LiteralPath $target) { throw "Choose a new output path. Already exists: $target" }
if ($target.StartsWith($inputRoot + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Keep the output outside the source data directory.'
}
$limit = $Profile -eq 'Limit1024'
$selection = Join-Path $PSScriptRoot 'texture-test\selection.txt'
$expected = @{}
foreach ($line in (Get-Content -LiteralPath (Join-Path $PSScriptRoot 'texture-test\checksums.txt'))) {
    $file,$fullHash,$limitHash = $line.Split(' ')
    $expected.Add($file, $(if ($limit) { $limitHash } else { $fullHash }))
}

Write-Host 'Checking the Redrive v1.0 inputs...'
$plan = @{}
foreach ($line in (Get-Content -LiteralPath $selection)) {
    $file,$hash,$names = $line.Split(' ')
    if ($file -cnotmatch '^(GLOBAL/INGAMEB\.BUN|TRACKS/TEX[12346][1-6](TRACK|LOCATION)\.tex)$') {
        throw 'Invalid selection path.'
    }
    $src = Join-Path $inputRoot $file
    if ((Get-FileHash -LiteralPath $src -Algorithm SHA256).Hash -ne $hash) {
        throw "Expected unmodified Redrive v1.0 data in $src. Check the installation."
    }
    $plan.Add($file, @{ Path=$src; Hash=$hash; Names=[string[]]$names.Split(',') })
}
if ($plan.Count -ne 61 -or $expected.Count -ne 61) { throw 'Incomplete test manifest.' }
if (!$OverlayOnly -and !(Test-Path -LiteralPath (Join-Path $inputRoot 'index.txt') -PathType Leaf)) {
    throw 'Missing data/index.txt. Select the game folder, or use -OverlayOnly for a partial tree.'
}
if (!('Redrive.TextureBuilder' -as [type])) {
    Add-Type -Path (Join-Path $PSScriptRoot 'texture-test\TextureBuilder.cs')
}
$builder = New-Object Redrive.TextureBuilder
$null = New-Item -Path $target -ItemType Directory -ErrorAction Stop
$dataOut = Join-Path $target 'data'
[void][IO.Directory]::CreateDirectory($dataOut)
if (!$OverlayOnly) {
    Write-Host 'Copying the rest of the game data to the test folder...'
    foreach ($item in (Get-ChildItem -LiteralPath $inputRoot -Recurse -Force)) {
        if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Link in game data: $($item.FullName)" }
        $rel = $item.FullName.Substring($inputRoot.Length+1).Replace('\','/')
        if ($plan.ContainsKey($rel)) { continue }
        $dest = Join-Path $dataOut $rel
        if ($item.PSIsContainer) { [void][IO.Directory]::CreateDirectory($dest); continue }
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($dest))
        [IO.File]::Copy($item.FullName,$dest,$false)
    }
}
$rows = foreach ($file in ($plan.Keys | Sort-Object)) {
    $job = $plan[$file]
    $src = [IO.File]::ReadAllBytes($job.Path)
    $built = $builder.Build($src,$job.Hash,$job.Names,$limit)
    $dest = Join-Path $dataOut $file
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($dest))
    $stream = [IO.File]::Open($dest,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write)
    try { $stream.Write($built,0,$built.Length) } finally { $stream.Dispose() }
    $sha = (Get-FileHash -LiteralPath $dest -Algorithm SHA256).Hash
    if ($sha -ne $expected[$file]) { throw "Test output failed verification: $file" }
    $extra = $built.Length - $src.Length
    Write-Host ('{0,-26} {1,2} resized, +{2,8} bytes' -f $file,$builder.Count,$extra)
    [pscustomobject]@{
        File=$file; Resized=$builder.Count; SourceBytes=$src.Length; OutputBytes=$built.Length
        AddedBytes=$extra; SHA256=$sha
    }
}
$builder.ClearCache()
$count = ($rows | Measure-Object Resized -Sum).Sum
if (($limit -and $count -ne 562) -or (!$limit -and $count -ne 610)) { throw 'Unexpected texture count.' }
$csvOptions = @{}
if ($PSVersionTable.PSVersion.Major -lt 6) { $csvOptions['NoTypeInformation'] = $true }
$rows | Export-Csv -LiteralPath (Join-Path $target 'texture-report.csv') -Encoding UTF8 @csvOptions
Write-Host "Verified $Profile. $count entries resized in 61 files. Output: $target"
if ($OverlayOnly) { Write-Host 'Overlay only. Use with a separate copy of Redrive v1.0.' }
else { Write-Host 'Place the developer port next to the new data directory for testing.' }
