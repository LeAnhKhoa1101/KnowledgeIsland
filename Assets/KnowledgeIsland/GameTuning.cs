using System;
using UnityEngine;

namespace KnowledgeIsland
{
    // Values shown on the "Forest Bridge Screen" component in the Inspector.
    // Change them there; a missing or wrong-sized list is restored to these defaults.

    [Serializable]
    public class StageTuning
    {
        [Tooltip("Tên màn hiển thị trên trang chính và tiêu đề.")]
        public string title = "";
        [Tooltip("Cấp độ câu hỏi thường (1–8). Boss tự dùng cấp này + 2.")]
        [Range(1, 8)] public int difficulty = 1;
        [Tooltip("Số câu đúng cần đạt ở phần học tập.")]
        [Range(3, 10)] public int questionCount = 5;
        [Tooltip("Số lần sai tối đa của phần học tập (màn 1: sai 5 lần thì cầu gãy).")]
        [Range(1, 10)] public int maxMistakes = 5;
        [Tooltip("Số đáp án mỗi câu (2–4).")]
        [Range(2, 4)] public int optionCount = 3;
        [Tooltip("Giây cho mỗi câu ở phần học tập. 0 = không giới hạn (mặc định: màn 1–2: 25, màn 3: 20, màn 4–5: 30 giây).")]
        [Range(0, 60)] public float secondsPerQuestion = 0;

        public StageTuning() { }

        public StageTuning(string title, int difficulty, int questionCount, int maxMistakes, int optionCount, float seconds)
        {
            this.title = title;
            this.difficulty = difficulty;
            this.questionCount = questionCount;
            this.maxMistakes = maxMistakes;
            this.optionCount = optionCount;
            secondsPerQuestion = seconds;
        }
    }

    [Serializable]
    public class BossTuning
    {
        public string bossName = "";
        [Tooltip("Máu boss: số đòn đúng cần để thắng.")]
        [Range(1, 12)] public int bossHp = 5;
        [Tooltip("Số tim của người chơi trong trận boss (tách riêng giới hạn sai của phần học tập).")]
        [Range(1, 6)] public int playerHearts = 3;
        [Tooltip("Giây trả lời mỗi câu boss.")]
        [Range(8, 60)] public float secondsPerQuestion = 25;
        [Tooltip("Sát thương mỗi câu đúng.")]
        [Range(1, 3)] public int damagePerCorrect = 1;
        [Tooltip("Số đáp án mỗi câu boss (2–4).")]
        [Range(2, 4)] public int optionCount = 3;

        [Header("Nhện")]
        [Tooltip("Số lần chạm để gỡ một mạng nhện phủ đáp án.")]
        [Range(1, 5)] public int webTapsToClear = 2;
        [Tooltip("Giây cộng thêm cho câu bị phủ mạng nhện.")]
        [Range(0, 15)] public float webExtraSeconds = 5;

        [Header("Tinh tinh")]
        [Tooltip("Tỉ lệ thời gian đã trôi qua thì tinh tinh rung dây làm đáp án đổi chỗ.")]
        [Range(.2f, .8f)] public float swapAtFraction = .45f;

        [Header("Kiến chúa")]
        [Tooltip("Mỗi lần bị kiến tấn công, lượt hành quân sau nhanh hơn tỉ lệ này.")]
        [Range(0, .5f)] public float speedupAfterHit = .15f;
        [Tooltip("Thời gian tối thiểu của một lượt hành quân.")]
        [Range(5, 30)] public float minimumSeconds = 12;

        [Header("Kền kền mẹ")]
        [Tooltip("Sát thương cộng thêm khi đúng liên tiếp từ câu thứ hai.")]
        [Range(0, 2)] public int comboBonus = 0;
        [Tooltip("Cứ mỗi N câu, kền kền bay cao và thời gian trả lời bị rút ngắn. 0 = tắt.")]
        [Range(0, 6)] public int highFlightEvery = 0;
        [Range(.4f, 1f)] public float highFlightTimeScale = .7f;

        public BossTuning() { }

        public BossTuning(string name, int hp, int hearts, float seconds, int options)
        {
            bossName = name;
            bossHp = hp;
            playerHearts = hearts;
            secondsPerQuestion = seconds;
            optionCount = options;
        }
    }

    [Serializable]
    public class BoatTuning
    {
        [Tooltip("Cấp độ câu hỏi màn chèo thuyền.")]
        [Range(1, 10)] public int difficulty = 6;
        [Tooltip("Số câu cần trả lời đúng để về đích.")]
        [Range(3, 20)] public int questionsToWin = 8;
        [Range(1, 6)] public int lives = 3;
        [Tooltip("Tốc độ cuộn ban đầu (chiều cao sông mỗi giây).")]
        [Range(.1f, 1f)] public float startSpeed = .28f;
        [Tooltip("Tốc độ tăng thêm sau mỗi câu đúng.")]
        [Range(0, .1f)] public float speedPerCorrect = .015f;
        [Range(.1f, 1.2f)] public float maxSpeed = .42f;
        [Tooltip("Thời gian thuyền chuyển một làn.")]
        [Range(.05f, .5f)] public float laneChangeSeconds = .15f;
        [Tooltip("Thời gian bảo vệ sau va chạm (không mất thêm mạng).")]
        [Range(.5f, 4f)] public float invulnerableSeconds = 1.5f;
        [Tooltip("Khoảng cách tối thiểu giữa hai hàng vật cản/đáp án, tính theo giây.")]
        [Range(.85f, 3f)] public float rowGapSeconds = 1.25f;
        [Tooltip("Quãng kéo ngang (tỉ lệ chiều rộng màn hình) để đổi một làn.")]
        [Range(.02f, .2f)] public float swipeThreshold = .05f;
    }

    public static class GameDefaults
    {
        public static StageTuning[] Stages()
        {
            return new[]
            {
                new StageTuning("Cây cầu trong rừng", 1, 5, 5, 3, 25),
                new StageTuning("Phá bụi rậm mở đường", 2, 5, 6, 3, 25),
                new StageTuning("Đu dây giữa các cây", 3, 5, 5, 3, 20),
                new StageTuning("Cuộc tấn công của bầy kiến", 4, 5, 5, 3, 30),
                new StageTuning("Bầy chim hung ác", 5, 6, 5, 4, 30),
                new StageTuning("Chèo thuyền vượt sông", 6, 8, 3, 2, 0)
            };
        }

        public static BossTuning[] Bosses()
        {
            var bosses = new[]
            {
                new BossTuning("Cá sấu", 4, 3, 25, 3),
                new BossTuning("Nhện", 5, 3, 25, 3),
                new BossTuning("Tinh tinh", 5, 3, 25, 3),
                new BossTuning("Kiến chúa", 5, 3, 25, 3),
                new BossTuning("Chim kền kền mẹ", 6, 3, 25, 4)
            };
            bosses[4].comboBonus = 1;
            bosses[4].highFlightEvery = 3;
            return bosses;
        }
    }
}
