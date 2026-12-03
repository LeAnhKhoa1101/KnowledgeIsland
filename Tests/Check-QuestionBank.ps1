# Checks the shared question bank without Unity: every level, every option count.
# Each generated question is re-evaluated independently (System.Data expression engine),
# so a generator bug cannot hide behind its own arithmetic.
$ErrorActionPreference = 'Stop'
Add-Type -TypeDefinition ([IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\Assets\KnowledgeIsland\QuestionBank.cs'), [Text.Encoding]::UTF8))
$table = New-Object System.Data.DataTable
$script:checks = 0

function Get-Value([string]$expr) {
    $e = $expr.Replace([string][char]0x00D7, '*').Replace(':', '/').Trim()
    $e = [regex]::Replace($e, '(\d+)', '$1.0')
    return [double]$table.Compute($e, $null)
}

function Test-Option([string]$prompt, [string]$option) {
    if ($prompt -match '^(\d+)% của (\d+) = \?$') {
        return [math]::Abs([double]$matches[1] * [double]$matches[2] / 100 - (Get-Value $option)) -lt 1e-9
    }
    if ($prompt -match '^(.*) = (\d+)\.\s+x = \?$') {
        $left = $matches[1].Replace('x', "($option)")
        return [math]::Abs((Get-Value $left) - [double]$matches[2]) -lt 1e-9
    }
    $parts = $prompt.Split('=')
    if ($parts.Count -ne 2) { throw "Unexpected prompt '$prompt'" }
    $left = $parts[0].Trim(); $right = $parts[1].Trim()
    if ($right -eq '?') { return [math]::Abs((Get-Value $left) - (Get-Value $option)) -lt 1e-9 }
    $left = $left.Replace('?', "($option)")
    return [math]::Abs((Get-Value $left) - (Get-Value $right)) -lt 1e-9
}

$rng = New-Object System.Random 20261204
for ($level = 1; $level -le 10; $level++) {
    foreach ($count in 2, 3, 4) {
        for ($i = 0; $i -lt 400; $i++) {
            $q = [KnowledgeIsland.QuestionBank]::Generate($level, $rng, $count)
            if ($q.Options.Length -ne $count) { throw "L$level '$($q.Prompt)': expected $count options, got $($q.Options.Length)" }
            if (($q.Options | Select-Object -Unique).Count -ne $count) { throw "L$level '$($q.Prompt)': duplicate options $($q.Options -join ', ')" }
            $correct = @()
            for ($j = 0; $j -lt $count; $j++) {
                if ($q.Options[$j].StartsWith('-')) { throw "L$level '$($q.Prompt)': negative option" }
                if (Test-Option $q.Prompt $q.Options[$j]) { $correct += $j }
            }
            if ($correct.Count -ne 1 -or $correct[0] -ne $q.CorrectIndex) {
                throw "L$level '$($q.Prompt)' options [$($q.Options -join ', ')] correct index $($q.CorrectIndex), evaluator found [$($correct -join ', ')]"
            }
            if ([string]::IsNullOrEmpty($q.Hint)) { throw "L$level '$($q.Prompt)': missing hint" }
            $script:checks++
        }
    }
}

# Level 1 must stay within 10 and use addition only (stage 1 rule).
for ($i = 0; $i -lt 500; $i++) {
    $q = [KnowledgeIsland.QuestionBank]::Generate(1, $rng, 3)
    if ($q.Prompt -notmatch '^\d+ \+ \d+ = \?$' -or [int]$q.CorrectText -gt 10) { throw "Level 1 out of range: $($q.Prompt)" }
    $script:checks++
}

# Boss rule: exactly two levels above the stage level, for every stage level the game allows.
for ($stage = 1; $stage -le 8; $stage++) {
    if ([KnowledgeIsland.QuestionBank]::BossDifficulty($stage) -ne $stage + 2) { throw "Boss difficulty for $stage is not +2" }
    $script:checks++
}
if ([KnowledgeIsland.QuestionBank]::ClampStageDifficulty(10) -ne 8) { throw 'Stage difficulty must leave room for +2' }
$script:checks++

# A deck does not repeat prompts inside one round.
$deck = New-Object KnowledgeIsland.QuestionDeck 7
$seen = @{}
for ($i = 0; $i -lt 8; $i++) {
    $p = $deck.Next(6, 3).Prompt
    if ($seen.ContainsKey($p)) { throw "Deck repeated '$p'" }
    $seen[$p] = $true
    $script:checks++
}

"Examples (stage level -> boss level):"
foreach ($stage in 1..6) {
    $n = [KnowledgeIsland.QuestionBank]::Generate($stage, $rng, 3)
    $b = [KnowledgeIsland.QuestionBank]::Generate([KnowledgeIsland.QuestionBank]::BossDifficulty($stage), $rng, 3)
    "  Level $stage '$($n.Prompt)' -> boss level $($stage + 2) '$($b.Prompt)'"
}
"PASS: $script:checks question-bank checks."
