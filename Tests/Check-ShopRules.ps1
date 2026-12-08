$ErrorActionPreference = 'Stop'
# Pure Shop/economy rules (Assets/KnowledgeIsland/Shop/ShopRules.cs) + the hint book against the real question bank.
$root = Join-Path $PSScriptRoot '..\Assets\KnowledgeIsland'
foreach ($file in "QuestionBank.cs", "Shop/ShopRules.cs", "BossRules.cs") { Add-Type -TypeDefinition ([IO.File]::ReadAllText((Join-Path $root $file), [Text.Encoding]::UTF8)) }
$script:checks = 0
function Assert-Equal($actual, $expected, $label) {
    if ($actual -ne $expected) { throw "$label expected $expected but got $actual" }
    $script:checks++
}
$E = [KnowledgeIsland.EconomyRules]

# Rewards (defaults from the design table: 30 / 50 / 80)
Assert-Equal ($E::StageGold(0, 30, 50, 80)) 0 'no gold for a loss'
Assert-Equal ($E::StageGold(1, 30, 50, 80)) 30 '1 star'
Assert-Equal ($E::StageGold(2, 30, 50, 80)) 50 '2 stars'
Assert-Equal ($E::StageGold(3, 30, 50, 80)) 80 '3 stars'
Assert-Equal ($E::CharmedStageGold(80, $true)) 160 'charm doubles completion gold'
Assert-Equal ($E::CharmedStageGold(80, $false)) 80 'no charm'
Assert-Equal ($E::StreakBonusDue(3, 3)) $true 'streak 3'
Assert-Equal ($E::StreakBonusDue(6, 3)) $true 'streak 6'
Assert-Equal ($E::StreakBonusDue(4, 3)) $false 'streak 4'
Assert-Equal ($E::StreakBonusDue(0, 3)) $false 'streak 0'
Assert-Equal ($E::AddGold(10, -50)) 0 'gold never negative'
Assert-Equal ($E::AddGold(10, 25)) 35 'gold add'

# Purchases
Assert-Equal ($E::CanAfford(150, 50, 3)) $true 'exactly enough for 3 items of 50'
Assert-Equal ($E::CanAfford(149, 50, 3)) $false 'one gold short'
Assert-Equal ($E::CanAfford(1000, 50, 0)) $false 'quantity 0 rejected'
Assert-Equal ($E::CanAfford(1000, 50, 6)) $false 'quantity above 5 rejected'
Assert-Equal ($E::Cost(120, 5)) 600 'cost of 5 potions'
Assert-Equal ($E::FitsInBag(97, 3)) $false 'stack cap 99'
Assert-Equal ($E::FitsInBag(96, 3)) $true 'stack fits'
Assert-Equal ($E::PotionAllowed(0, 0, 2)) $false 'potion needs a lost turn'
Assert-Equal ($E::PotionAllowed(1, 2, 2)) $false 'max 2 potions per round'
Assert-Equal ($E::PotionAllowed(2, 1, 2)) $true 'potion allowed'
Assert-Equal ($E::FirstClearId(0)) 'first:stage_1' 'first clear id'
Assert-Equal ($E::FirstDrawingId('spider')) 'first:draw_spider' 'first drawing id'

# Crystal: double damage on the next correct answer only
$f = New-Object KnowledgeIsland.BossFight 5, 3, 1, 0
Assert-Equal ($f.AnswerCorrect(2)) 2 'crystal doubles damage'
Assert-Equal $f.BossHp 3 'boss hp after crystal hit'
Assert-Equal ($f.AnswerCorrect()) 1 'normal damage afterwards'
$f.AnswerWrong()
Assert-Equal ($f.RestoreHeart()) $true 'potion restores a heart'
Assert-Equal $f.Hearts 3 'hearts back to max'
Assert-Equal ($f.RestoreHeart()) $false 'never above max hearts'
$f.AnswerWrongBlocked()
Assert-Equal $f.Hearts 3 'shield: no heart lost'
Assert-Equal $f.Streak 0 'shield: streak still resets'

# Hint book: the spec example, then every generated question of every level never shows the answer.
$H = [KnowledgeIsland.HintBook]
Assert-Equal ($H::Strategy('18 + 9 = ?', '27', '')) 'Hãy cộng 18 với 10, sau đó trừ đi 1.' 'spec example 18 + 9'
$rng = New-Object System.Random 2026
$kinds = @{}
for ($level = 1; $level -le 10; $level++) {
    for ($i = 0; $i -lt 400; $i++) {
        $q = [KnowledgeIsland.QuestionBank]::Generate($level, $rng, 4)
        $hint = $H::Strategy($q.Prompt, $q.CorrectText, $q.Hint)
        if ([string]::IsNullOrWhiteSpace($hint)) { throw "empty hint for $($q.Prompt)" }
        if ($H::RevealsAnswer($hint, $q.CorrectText)) { throw "hint reveals the answer: $($q.Prompt) -> $hint" }
        $script:checks++
        if ($q.Prompt -match ' \+ ') { $kinds['+'] = 1 } elseif ($q.Prompt -match ' - ') { $kinds['-'] = 1 } elseif ($q.Prompt -match '×') { $kinds['x'] = 1 } elseif ($q.Prompt -match ' : ') { $kinds[':'] = 1 }
    }
}
Assert-Equal $kinds.Count 4 'hints cover + - x :'
"Check-ShopRules: $($script:checks) checks passed"
