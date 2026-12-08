using UnityEngine;

namespace KnowledgeIsland
{
    // All reward numbers in one place (Resources/Shop/Economy.asset). Defaults = the design table.
    [CreateAssetMenu(fileName = "Economy", menuName = "Knowledge Island/Economy Config")]
    public sealed class EconomyConfig : ScriptableObject
    {
        [Header("Phần thưởng thường (cộng dồn)")]
        [Min(0)] public int goldPerCorrect = 10;
        [Tooltip("Số câu đúng liên tiếp để nhận thưởng chuỗi.")]
        [Min(1)] public int streakLength = 3;
        [Min(0)] public int streakBonus = 20;
        [Min(0)] public int stageGoldOneStar = 30;
        [Min(0)] public int stageGoldTwoStars = 50;
        [Min(0)] public int stageGoldThreeStars = 80;

        [Header("Phần thưởng lần đầu (chỉ nhận một lần)")]
        [Min(0)] public int firstClearBonus = 100;
        [Min(0)] public int finalBossBonus = 300;
        [Tooltip("Màn có boss cuối (0-based). Màn 5 = Kền kền mẹ.")]
        [Range(0, 5)] public int finalBossStage = 4;
        [Tooltip("Lần đầu máy nhận ra hình vẽ một sinh vật trong Bảo tàng (thay cho khám phá AR).")]
        [Min(0)] public int firstDiscoveryBonus = 30;

        [Header("Giới hạn")]
        [Tooltip("Giây chặn bấm liên tục khi mua (chống trừ vàng hai lần).")]
        [Range(.1f, 2f)] public float purchaseCooldown = .5f;
    }
}
