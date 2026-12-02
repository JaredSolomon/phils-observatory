# Writes GameData/PhilsObservatory/Experiments/Surveys.cfg: one Kerbalism survey experiment per
# studyable body. Keep the list in step with the BODY entries in PhilsObservatory.cfg.
$bodies = 'Minmus', 'Moho', 'Eve', 'Duna', 'Ike', 'Gilly', 'Dres', 'Jool', 'Laythe', 'Vall', 'Tylo', 'Bop', 'Pol', 'Eeloo'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$sb = New-Object System.Text.StringBuilder
[void]$sb.AppendLine('// One survey per studyable body, carried by Kerbalism as one file about that body. Made by Tools/Make-Surveys.ps1.')
[void]$sb.AppendLine('// Size: baseValue x dataScale = 5000 MB. The plugin sets each scienceCap at the main menu so every body pays the same.')
[void]$sb.AppendLine('// Its only subject is the body itself, in space (InSpaceHigh, no biomes), wherever the telescope is.')
foreach ($b in $bodies) {
    [void]$sb.Append(@"

EXPERIMENT_DEFINITION
{
	id = PhilsObservatory_${b}
	title = Telescope survey of ${b}
	baseValue = 100
	scienceCap = 100
	dataScale = 50
	requireAtmosphere = False
	situationMask = 32
	biomeMask = 0
	KERBALISM_EXPERIMENT
	{
		Situation = InSpaceHigh
		BodyAllowed = ${b}
	}
	RESULTS
	{
		default = Telescope observations of ${b}: its shape, size and orbit, a little sharper with every gigabyte.
	}
}
"@)
}
$out = Join-Path $repo 'GameData\PhilsObservatory\Experiments\Surveys.cfg'
[IO.File]::WriteAllText($out, $sb.ToString().Replace("`r`n", "`n") + "`n", (New-Object Text.UTF8Encoding($false)))
"Wrote $($bodies.Count) surveys to $out"
