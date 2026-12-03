$ErrorActionPreference = 'Stop'
Add-Type -Path (Join-Path $PSScriptRoot '..\Assets\KnowledgeIsland\ProgressRules.cs')
$script:checks = 0
function Assert-Equal($actual, $expected, $label) {
    if ($actual -ne $expected) { throw "$label expected $expected but got $actual" }
    $script:checks++
}

# Test each boundary of the first-attempt star rule, including failed runs.
for ($first = 0; $first -le 5; $first++) {
    $expected = @(1, 1, 1, 2, 2, 3)[$first]
    Assert-Equal ([KnowledgeIsland.ProgressRules]::Stars($true, $first)) $expected "stars/$first"
    Assert-Equal ([KnowledgeIsland.ProgressRules]::Stars($false, $first)) 0 "failure/$first"
}
$best = [int[]]@(0,0,0,0,0,0,0,0,0)
Assert-Equal ([KnowledgeIsland.ProgressRules]::RecordResult($best, 0, $false, 2)) 0 'no failure XP'
Assert-Equal $best[0] 0 'no failure clear'
Assert-Equal ([KnowledgeIsland.ProgressRules]::RecordResult($best, 0, $true, 3)) 100 'first win'
Assert-Equal ([KnowledgeIsland.ProgressRules]::RecordResult($best, 0, $true, 5)) 0 'replay'
Assert-Equal $best[0] 3 'improved stars'
Assert-Equal ([KnowledgeIsland.ProgressRules]::RecordResult($best, 0, $true, 1)) 0 'duplicate reward'
Assert-Equal $best[0] 3 'retain best stars'
Assert-Equal ([KnowledgeIsland.ProgressRules]::TotalXp($best)) 100 'XP after repeated win'
Assert-Equal ([KnowledgeIsland.ProgressRules]::Level(100)) 1 'first clear level'

# Legacy saves: existing best-star entries are the one-time reward record.
$legacy = [int[]]@(3,1,0,0,0,0,0,0,0)
Assert-Equal ([KnowledgeIsland.ProgressRules]::TotalXp($legacy)) 200 'legacy recognition'
$reload = [int[]]$legacy.Clone()
Assert-Equal ([KnowledgeIsland.ProgressRules]::TotalXp($reload)) 200 'reload recognition'
Assert-Equal ([KnowledgeIsland.ProgressRules]::RecordResult($reload, 1, $true, 5)) 0 'legacy replay'
Assert-Equal ([KnowledgeIsland.ProgressRules]::TotalXp($reload)) 200 'no legacy duplication'
Assert-Equal ([KnowledgeIsland.ProgressRules]::RecordResult($reload, 2, $true, 0)) 100 'third stage'
Assert-Equal ([KnowledgeIsland.ProgressRules]::Level([KnowledgeIsland.ProgressRules]::TotalXp($reload))) 2 'level up'
Assert-Equal ([KnowledgeIsland.ProgressRules]::Level(299)) 1 'level lower boundary'
Assert-Equal ([KnowledgeIsland.ProgressRules]::Level(600)) 3 'level 3'
Assert-Equal ([KnowledgeIsland.ProgressRules]::Level(900)) 4 'level 4'
$empty = [int[]]@(0,0,0)
Assert-Equal ([KnowledgeIsland.ProgressRules]::IsUnlocked($empty, 0, 3)) $true 'first stage open'
Assert-Equal ([KnowledgeIsland.ProgressRules]::IsUnlocked($empty, 1, 3)) $false 'second stage locked'
Assert-Equal ([KnowledgeIsland.ProgressRules]::IsUnlocked($empty, 2, 3)) $false 'third stage locked'
$empty[0] = 1
Assert-Equal ([KnowledgeIsland.ProgressRules]::IsUnlocked($empty, 1, 3)) $true 'second stage open at 100 XP'
Assert-Equal ([KnowledgeIsland.ProgressRules]::IsUnlocked($empty, 2, 3)) $false 'no skipping second stage'
$empty[1] = 1
Assert-Equal ([KnowledgeIsland.ProgressRules]::IsUnlocked($empty, 2, 3)) $true 'third stage open at 200 XP'
Assert-Equal ([KnowledgeIsland.ProgressRules]::RecordResult($empty, 2, $true, 5)) 100 'third stage first clear'
Assert-Equal ([KnowledgeIsland.ProgressRules]::TotalXp($empty)) 300 'three stage total'
Assert-Equal ([KnowledgeIsland.ProgressRules]::RecordResult($empty, 2, $true, 5)) 0 'third stage replay'
Assert-Equal ([KnowledgeIsland.ProgressRules]::IsUnlocked($empty, 3, 3)) $false 'unbuilt stage unavailable'
Assert-Equal ([KnowledgeIsland.ProgressRules]::IsUnlocked($empty, -1, 3)) $false 'negative stage unavailable'
$rewardState = [int[]]@(0,0,0)
$before = [KnowledgeIsland.ProgressRules]::IsUnlocked($rewardState, 1, 3)
[void][KnowledgeIsland.ProgressRules]::RecordResult($rewardState, 0, $true, 5)
$after = [KnowledgeIsland.ProgressRules]::IsUnlocked($rewardState, 1, 3)
Assert-Equal ((-not $before) -and $after) $true 'announce new stage once'
$before = $after
[void][KnowledgeIsland.ProgressRules]::RecordResult($rewardState, 0, $true, 5)
Assert-Equal ((-not $before) -and [KnowledgeIsland.ProgressRules]::IsUnlocked($rewardState, 1, 3)) $false 'no replay unlock announcement'
Assert-Equal ([KnowledgeIsland.ProgressRules]::IsUnlocked($empty, 3, 3)) $false 'no fourth stage announcement'
"PASS: $script:checks progression rule checks. Unity UI and PlayerPrefs not exercised."
