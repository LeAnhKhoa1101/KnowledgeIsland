$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '..\Assets\KnowledgeIsland'
foreach ($file in 'BossRules.cs', 'BoatRules.cs') { Add-Type -TypeDefinition ([IO.File]::ReadAllText((Join-Path $root $file), [Text.Encoding]::UTF8)) }
$script:checks = 0
function Assert-Equal($actual, $expected, $label) {
    if ($actual -ne $expected) { throw "$label expected $expected but got $actual" }
    $script:checks++
}

# Boss fight: correct answers hurt the boss, wrong answers cost one heart.
$f = New-Object KnowledgeIsland.BossFight 4, 3, 1, 0
Assert-Equal ($f.AnswerCorrect()) 1 'basic hit'
$f.AnswerWrong()
Assert-Equal $f.Hearts 2 'boss counter-attack'
Assert-Equal $f.Streak 0 'streak reset'
[void]$f.AnswerCorrect(); [void]$f.AnswerCorrect(); [void]$f.AnswerCorrect()
Assert-Equal $f.BossDefeated $true 'boss defeated after 4 hits'
Assert-Equal ($f.AnswerCorrect()) 0 'no damage after the fight ends'
Assert-Equal $f.Asked 5 'questions asked'
Assert-Equal $f.Correct 4 'correct answers'

$l = New-Object KnowledgeIsland.BossFight 5, 3, 1, 0
$l.AnswerWrong(); $l.AnswerWrong(); $l.AnswerWrong()
Assert-Equal $l.PlayerDefeated $true 'explorer out of hearts'
$l.AnswerWrong()
Assert-Equal $l.Hearts 0 'hearts never negative'

# Vulture combo: the second correct answer in a row deals the bonus.
$v = New-Object KnowledgeIsland.BossFight 6, 3, 1, 1
Assert-Equal ($v.AnswerCorrect()) 1 'combo first'
Assert-Equal ($v.AnswerCorrect()) 2 'combo second'
$v.AnswerWrong()
Assert-Equal ($v.AnswerCorrect()) 1 'combo reset after miss'
Assert-Equal ([KnowledgeIsland.BossRules]::VultureHighFlight(3, 3)) $true 'high flight every 3rd'
Assert-Equal ([KnowledgeIsland.BossRules]::VultureHighFlight(2, 3)) $false 'low flight'
Assert-Equal ([KnowledgeIsland.BossRules]::VultureHighFlight(0, 3)) $false 'first question low'
# Ant queen: faster marches after hits, never below the minimum.
Assert-Equal ([KnowledgeIsland.BossRules]::AntMarchSeconds(25, 0, .15, 12)) 25 'ant base time'
if ([KnowledgeIsland.BossRules]::AntMarchSeconds(25, 1, .15, 12) -ge 25) { throw 'ant speed-up missing' }; $script:checks++
Assert-Equal ([KnowledgeIsland.BossRules]::AntMarchSeconds(25, 20, .15, 12)) 12 'ant minimum time'

# Boat planner fairness over many rows.
$p = New-Object KnowledgeIsland.BoatPlanner 99
$sinceAnswer = 0
for ($i = 0; $i -lt 5000; $i++) {
    $progress = ($i % 100) / 100
    $row = $p.Next(($i % 7) -ne 0, $progress)
    if (-not [KnowledgeIsland.BoatRules]::HasFreeLane($row)) { throw "row $i blocks all lanes" }
    $obstacles = [KnowledgeIsland.BoatRules]::CountOf($row, [KnowledgeIsland.BoatCell]::Obstacle)
    if ($row.IsAnswerRow) {
        Assert-Equal $obstacles 0 "answer row $i has no obstacle"
        Assert-Equal ([KnowledgeIsland.BoatRules]::CountOf($row, [KnowledgeIsland.BoatCell]::Correct)) 1 "answer row $i one correct"
        Assert-Equal ([KnowledgeIsland.BoatRules]::CountOf($row, [KnowledgeIsland.BoatCell]::Wrong)) 1 "answer row $i one wrong"
        if ($sinceAnswer -lt 1) { throw "answer rows $i back to back" }
        $sinceAnswer = 0
    } else {
        if ($obstacles -lt 1 -or $obstacles -gt 2) { throw "row $i has $obstacles obstacles" }
        $sinceAnswer++
        $script:checks++
    }
}
# Spacing: reaction time plus two lane changes.
Assert-Equal ([math]::Round([KnowledgeIsland.BoatRules]::MinGapSeconds(.15), 3)) 0.85 'minimum gap'
Assert-Equal ([math]::Round([KnowledgeIsland.BoatRules]::Speed(.3, .015, .46, 100), 3)) 0.46 'speed cap'
"PASS: $script:checks boss and boat rule checks."
