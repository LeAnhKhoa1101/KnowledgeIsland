$ErrorActionPreference = 'Stop'
Add-Type -TypeDefinition ([IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\Assets\KnowledgeIsland\ProgressRules.cs'), [Text.Encoding]::UTF8))
$script:checks = 0
function Assert-Equal($actual, $expected, $label) {
    if ($actual -ne $expected) { throw "$label expected $expected but got $actual" }
    $script:checks++
}
$R = [KnowledgeIsland.ProgressRules]

# Five-question rule, including failed runs.
for ($first = 0; $first -le 5; $first++) {
    $expected = @(1, 1, 1, 2, 2, 3)[$first]
    Assert-Equal ($R::Stars($true, $first)) $expected "stars/$first"
    Assert-Equal ($R::Stars($false, $first)) 0 "failure/$first"
}
# Ratio rule for stages with a boss phase: >=90% = 3, >=60% = 2, else 1.
Assert-Equal ($R::Stars($true, 10, 10)) 3 'ratio 10/10'
Assert-Equal ($R::Stars($true, 9, 10)) 3 'ratio 9/10'
Assert-Equal ($R::Stars($true, 8, 10)) 2 'ratio 8/10'
Assert-Equal ($R::Stars($true, 6, 10)) 2 'ratio 6/10'
Assert-Equal ($R::Stars($true, 5, 10)) 1 'ratio 5/10'
Assert-Equal ($R::Stars($true, 0, 0)) 1 'won with no questions'
Assert-Equal ($R::Stars($true, 12, 10)) 3 'clamped ratio'
# Boat: accuracy stars capped by lives left, never below 1 for a win.
Assert-Equal ($R::BoatStars($true, 8, 8, 3)) 3 'boat perfect'
Assert-Equal ($R::BoatStars($true, 8, 8, 1)) 1 'boat one life'
Assert-Equal ($R::BoatStars($true, 5, 8, 3)) 2 'boat accuracy'
Assert-Equal ($R::BoatStars($false, 8, 8, 3)) 0 'boat lost'

$best = [int[]]@(0,0,0,0,0,0)
Assert-Equal ($R::RecordResult($best, 0, $false, 2)) 0 'no failure XP'
Assert-Equal $best[0] 0 'no failure clear'
Assert-Equal ($R::RecordResult($best, 0, $true, 3)) 100 'first win'
Assert-Equal ($R::RecordResult($best, 0, $true, 5)) 0 'replay'
Assert-Equal $best[0] 3 'improved stars'
Assert-Equal ($R::RecordStars($best, 0, 1)) 0 'duplicate reward'
Assert-Equal $best[0] 3 'retain best stars'
Assert-Equal ($R::RecordStars($best, 1, 0)) 0 'zero stars is not a clear'
Assert-Equal $best[1] 0 'zero stars not saved'
Assert-Equal ($R::TotalXp($best)) 100 'XP after repeated win'
Assert-Equal ($R::Level(100)) 1 'first clear level'
Assert-Equal ($R::Level(299)) 1 'level lower boundary'
Assert-Equal ($R::Level(300)) 2 'level 2'
Assert-Equal ($R::Level(600)) 3 'level 3 = all six stages'

# Unlocking: six stages, each opened by clearing the previous one (boss included).
$empty = [int[]]@(0,0,0,0,0,0)
Assert-Equal ($R::IsUnlocked($empty, 0, 6)) $true 'first stage open'
for ($s = 1; $s -lt 6; $s++) { Assert-Equal ($R::IsUnlocked($empty, $s, 6)) $false "stage $($s + 1) locked" }
for ($s = 0; $s -lt 6; $s++) {
    $before = $R::IsUnlocked($empty, $s + 1, 6)
    Assert-Equal ($R::RecordStars($empty, $s, 2)) 100 "stage $($s + 1) first clear"
    if ($s -lt 5) {
        Assert-Equal ((-not $before) -and $R::IsUnlocked($empty, $s + 1, 6)) $true "stage $($s + 2) announced once"
        Assert-Equal ($R::IsUnlocked($empty, $s + 2, 6)) ($s + 2 -le 5 -and $false) "no skipping to stage $($s + 3)"
    }
}
Assert-Equal ($R::TotalXp($empty)) 600 'six stage total'
Assert-Equal ($R::AllCleared($empty)) $true 'all cleared'
Assert-Equal ($R::IsUnlocked($empty, 6, 6)) $false 'no seventh stage'
Assert-Equal ($R::IsUnlocked($empty, -1, 6)) $false 'negative stage unavailable'
Assert-Equal ($R::AllCleared([int[]]@(3,3,3,3,3,0))) $false 'not all cleared'
"PASS: $script:checks progression rule checks. Unity UI and PlayerPrefs not exercised."
