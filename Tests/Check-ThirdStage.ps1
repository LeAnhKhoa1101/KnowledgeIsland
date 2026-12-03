$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '..\Assets\KnowledgeIsland\ForestBridgeScreen.cs') -Raw -Encoding utf8
$block = [regex]::Match($source, '(?s)if \(level == 2\)\s*\{(.*?)\n\s*\}').Groups[1].Value
$prompts = [regex]::Matches($block, '"([\d?]+) ([+-]) ([\d?]+) = (\d+)"')
$options = [regex]::Matches($block, '\{(\d+),(\d+),(\d+)\}')
$indices = [regex]::Match($source, 'int\[\] correct = \{ ([^}]+) \}').Groups[1].Value.Split(',') | ForEach-Object { [int]$_.Trim() }
if ($prompts.Count -ne 5 -or $options.Count -ne 5) { throw 'Expected five third-stage questions and options' }
for ($i = 0; $i -lt 5; $i++) {
    $q = $prompts[$i]
    $matches = @()
    for ($j = 0; $j -lt 3; $j++) {
        $choice = [int]$options[$i].Groups[$j + 1].Value
        $left = if ($q.Groups[1].Value -eq '?') { $choice } else { [int]$q.Groups[1].Value }
        $right = if ($q.Groups[3].Value -eq '?') { $choice } else { [int]$q.Groups[3].Value }
        $result = if ($q.Groups[2].Value -eq '+') { $left + $right } else { $left - $right }
        if ($result -eq [int]$q.Groups[4].Value) { $matches += $j }
    }
    if ($matches.Count -ne 1 -or $matches[0] -ne $indices[$i]) { throw "Incorrect or ambiguous question $i" }
}
'PASS: all five missing-number questions have exactly one correct configured option.'
