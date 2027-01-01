# Original synthetic effects for Newt. No sampled recordings or musical material.
param([string]$OutputDirectory = "$PSScriptRoot/../src/Newt.Game/Content/Sounds")
$clips = @(
    @('anti-materiel-rifle.wav', .32, 61, 0),
    @('missile-launch.wav', .55, 83, 1),
    @('missile-launch2.wav', .65, 97, 1),
    @('zoom-in.wav', .12, 113, 2),
    @('zoom-out.wav', .15, 127, 3),
    @('impact.wav', 1.1, 139, 4)
)
foreach ($clip in $clips) {
    $rate = 22050
    $count = [int]($rate * $clip[1])
    $rng = [Random]::new([int]$clip[2])
    $buffer = [byte[]]::new($count * 2)
    $filtered = 0.0
    $held = 0.0
    for ($i = 0; $i -lt $count; $i++) {
        $t = $i / [double]$rate
        $p = $i / [double]$count
        if ($i % 3 -eq 0) { $held = $rng.NextDouble() * 2 - 1 }
        $filtered = $filtered * .88 + $held * .12
        $value = switch ([int]$clip[3]) {
            0 { ($held * .55 + $filtered * .8) * [Math]::Exp(-$t * 17) }
            1 { ($held * .25 + $filtered) * [Math]::Sin([Math]::PI * $p) * [Math]::Exp(-$p) }
            2 { $held * .35 * [Math]::Sin([Math]::PI * $p) * $p }
            3 { $held * .35 * [Math]::Sin([Math]::PI * $p) * (1 - $p) }
            4 { ($held * .35 * [Math]::Exp(-$t * 18) + $filtered * 1.8 * [Math]::Exp(-$t * 4) + [Math]::Sin(2 * [Math]::PI * (65 * $t - 18 * $t * $t)) * .35 * [Math]::Exp(-$t * 7)) }
        }
        # Sample hold and 8-bit amplitude steps create a deliberately crunchy effect.
        $value = [Math]::Round([Math]::Clamp($value, -.9, .9) * 127) / 127
        $sample = [BitConverter]::GetBytes([int16]($value * 32767))
        $buffer[$i * 2] = $sample[0]; $buffer[$i * 2 + 1] = $sample[1]
    }
    $path = Join-Path $OutputDirectory $clip[0]
    $writer = [IO.BinaryWriter]::new([IO.File]::Create($path))
    try {
        $writer.Write([Text.Encoding]::ASCII.GetBytes('RIFF')); $writer.Write([int](36 + $buffer.Length))
        $writer.Write([Text.Encoding]::ASCII.GetBytes('WAVEfmt ')); $writer.Write([int]16)
        $writer.Write([int16]1); $writer.Write([int16]1); $writer.Write([int]$rate)
        $writer.Write([int]($rate * 2)); $writer.Write([int16]2); $writer.Write([int16]16)
        $writer.Write([Text.Encoding]::ASCII.GetBytes('data')); $writer.Write([int]$buffer.Length); $writer.Write($buffer)
    } finally { $writer.Dispose() }
}
