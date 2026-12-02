# Makes Phil's Observatory's three telescope textures from the originals they borrow, recolored so
# they don't look like Tarsier's own telescopes: every gold or yellow foil and mirror becomes the
# mod's blue; greys, blacks, whites and lenses are untouched. Also copies the three models.
# Reads (never changes) a KSP install that has ResearchBodies and Tarsier Space Tech:
#   ResearchBodies' TB-75M (art CC BY-NC-SA 4.0, see LICENSE-ART.md) -> Parts/PO1
#   Tarsier's Space Telescope (MIT)                                 -> Parts/PO2
#   Tarsier's Deep Space Telescope (MIT)                            -> Parts/PO3
# Writes the .mu and .png files into GameData/PhilsObservatory/Parts and before/after pictures into art/.
param(
  [string]$KspRoot = 'C:\Program Files (x86)\Steam\steamapps\common\Kerbal Space Program',
  [double]$Hue = 212
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$G = "$KspRoot\GameData"
$parts = "$repo\GameData\PhilsObservatory\Parts"
$tmp = Join-Path $env:TEMP 'PhilsObservatoryTextures'
New-Item -ItemType Directory -Force $tmp, "$repo\art" | Out-Null

# The tool uses C# 7, newer than PowerShell's own compiler: build it with Visual Studio's.
$csc = Get-ChildItem 'C:\Program Files\Microsoft Visual Studio' -Recurse -Filter csc.exe -ErrorAction SilentlyContinue |
  Where-Object { $_.FullName -match 'Roslyn' } | Select-Object -First 1 -ExpandProperty FullName
if (-not $csc) { throw 'Visual Studio C# compiler not found' }
$dll = "$tmp\TextureTool-$((Get-Date).Ticks).dll"
& $csc /nologo /target:library /out:$dll /r:System.Drawing.dll "$PSScriptRoot\TextureTool.cs"
if (-not (Test-Path $dll)) { throw 'TextureTool did not build' }
Add-Type -Path $dll

$tb  = "$G\REPOSoftTech\ResearchBodies\Parts\telescope"
$tst = "$G\TarsierSpaceTech\Parts"

# PO-1: the TB-75M. Its gold panels go blue, and its printed name becomes PO-1 Spotter.
$src = [TextureTool]::ReadPng("$tb\TB-75M.png")
$new = [TextureTool]::Recolor($src, 50, 30, 0.2, $Hue, 0.85)
[TextureTool]::Relabel($new, 615, 328, 172, 28, 'PO-1 Spotter', 'Georgia', 19, 0xE0161B26)
Copy-Item "$tb\TB-75M.mu" "$parts\PO1\TB-75M.mu" -Force
[TextureTool]::SavePng($new, "$parts\PO1\TB-75M.png")
[TextureTool]::SideBySide($src, $new, 512, "$repo\art\PO1-before-after.png")

# PO-2: Tarsier's Space Telescope. The hexagon mirror and the sensor go a paler, mirror-like blue.
$src = [TextureTool]::ReadDxt1("$tst\SpaceTelescope\texture.dds")
$new = [TextureTool]::Recolor($src, 55, 30, 0.2, $Hue, 0.65)
Copy-Item "$tst\SpaceTelescope\model.mu" "$parts\PO2\model.mu" -Force
[TextureTool]::SavePng($new, "$parts\PO2\texture.png")
[TextureTool]::SideBySide($src, $new, 512, "$repo\art\PO2-before-after.png")

# PO-3: Tarsier's Deep Space Telescope. The crinkled gold foil goes blue.
$src = [TextureTool]::ReadDxt1("$tst\AdvSpaceTelescope\texture001.dds")
$new = [TextureTool]::Recolor($src, 40, 32, 0.2, $Hue, 0.8)
Copy-Item "$tst\AdvSpaceTelescope\model.mu" "$parts\PO3\model.mu" -Force
[TextureTool]::SavePng($new, "$parts\PO3\texture001.png")
[TextureTool]::SideBySide($src, $new, 512, "$repo\art\PO3-before-after.png")

# The originals, model and .png texture side by side, for the in-game check's before/after picture only
# (Tests/InGame/before/PO1-3, not shipped). KSP's MODEL texture swap fails on the Deep Space model, so the
# test parts load these copies whole instead.
$before = "$repo\Tests\InGame\before"
if (Test-Path $before) { Remove-Item $before -Recurse -Force }
New-Item -ItemType Directory -Force "$before\PO1", "$before\PO2", "$before\PO3" | Out-Null
Copy-Item "$tb\TB-75M.mu" "$before\PO1\TB-75M.mu"; Copy-Item "$tb\TB-75M.png" "$before\PO1\TB-75M.png"
Copy-Item "$tst\SpaceTelescope\model.mu" "$before\PO2\model.mu"; [TextureTool]::SavePng([TextureTool]::ReadDxt1("$tst\SpaceTelescope\texture.dds"), "$before\PO2\texture.png")
Copy-Item "$tst\AdvSpaceTelescope\model.mu" "$before\PO3\model.mu"; [TextureTool]::SavePng([TextureTool]::ReadDxt1("$tst\AdvSpaceTelescope\texture001.dds"), "$before\PO3\texture001.png")

Get-ChildItem $parts -Recurse -File | Where-Object { $_.Extension -in '.mu', '.png' } |
  ForEach-Object { '{0,-40} {1,9} {2}' -f $_.FullName.Substring($repo.Length + 1), $_.Length, (Get-FileHash $_.FullName -Algorithm MD5).Hash.Substring(0, 8).ToLower() }
