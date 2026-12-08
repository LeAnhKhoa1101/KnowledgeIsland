namespace KnowledgeIsland
{
    // Educational content of the 3D museum (one entry per boss creature, same order as SaveData.CreatureIds).
    public sealed class CreatureInfo
    {
        public string Id, Name, Group, Habitat;
        public int Stage;                    // boss of stage (0-based) that unlocks it
        public string[] Facts;
        public Quiz[] Quizzes;
        public string DrawTarget;            // what the sketch model calls it
    }

    public sealed class Quiz
    {
        public string Question;
        public string[] Options;
        public int Correct;
        public string Explain;
        public Quiz(string question, int correct, string explain, params string[] options) { Question = question; Correct = correct; Explain = explain; Options = options; }
    }

    public static class CreatureCatalog
    {
        public static readonly CreatureInfo[] All =
        {
            new CreatureInfo
            {
                Id = "crocodile", Name = "Cá sấu", Group = "Bò sát", Habitat = "Sông, hồ, đầm lầy vùng nhiệt đới", Stage = 0,
                DrawTarget = "cá sấu",
                Facts = new[]
                {
                    "Cá sấu là loài bò sát, đẻ trứng và có da phủ vảy sừng cứng.",
                    "Răng cá sấu rụng rồi mọc lại nhiều lần trong suốt cuộc đời.",
                    "Nhiệt độ của ổ trứng quyết định cá sấu con là đực hay cái.",
                    "Ở Việt Nam, cá sấu nước ngọt (cá sấu Xiêm) được bảo tồn ở Bàu Sấu, Vườn quốc gia Cát Tiên.",
                },
                Quizzes = new[]
                {
                    new Quiz("Cá sấu thuộc nhóm động vật nào?", 0, "Cá sấu là bò sát, giống rắn và rùa.", "Bò sát", "Cá", "Lưỡng cư"),
                    new Quiz("Cá sấu con ra đời bằng cách nào?", 1, "Cá sấu mẹ đẻ trứng và canh giữ ổ trứng.", "Mẹ đẻ con", "Nở ra từ trứng", "Mọc ra từ hạt"),
                },
            },
            new CreatureInfo
            {
                Id = "spider", Name = "Nhện", Group = "Lớp hình nhện (không phải côn trùng)", Habitat = "Khắp nơi: rừng, vườn, nhà ở", Stage = 1,
                DrawTarget = "nhện",
                Facts = new[]
                {
                    "Nhện có 8 chân, còn côn trùng chỉ có 6 chân, nên nhện không phải côn trùng.",
                    "Phần lớn các loài nhện có 8 mắt.",
                    "Tơ nhện rất bền: nếu so cùng khối lượng, tơ nhện bền ngang thép.",
                    "Nhện ăn muỗi, ruồi và sâu hại, nên là bạn của nhà nông.",
                },
                Quizzes = new[]
                {
                    new Quiz("Nhện có bao nhiêu chân?", 2, "Nhện có 8 chân.", "6 chân", "4 chân", "8 chân"),
                    new Quiz("Vì sao nhện không phải côn trùng?", 0, "Côn trùng có 6 chân, nhện có 8 chân.", "Vì nhện có 8 chân", "Vì nhện biết bay", "Vì nhện sống dưới nước"),
                },
            },
            new CreatureInfo
            {
                Id = "chimpanzee", Name = "Tinh tinh", Group = "Thú – bộ Linh trưởng (vượn lớn)", Habitat = "Rừng nhiệt đới châu Phi", Stage = 2,
                DrawTarget = "tinh tinh (mô hình nhận dạng 'khỉ')",
                Facts = new[]
                {
                    "Tinh tinh là họ hàng gần nhất của con người, giống chúng ta khoảng 98–99% về ADN.",
                    "Tinh tinh không có đuôi – đó là cách phân biệt vượn lớn với khỉ.",
                    "Chúng biết dùng que để bắt mối và dùng đá để đập vỡ hạt cứng.",
                    "Tinh tinh sống theo bầy và giao tiếp bằng tiếng kêu, nét mặt, cử chỉ.",
                },
                Quizzes = new[]
                {
                    new Quiz("Tinh tinh sống tự nhiên ở châu lục nào?", 1, "Tinh tinh sống trong rừng ở châu Phi.", "Châu Úc", "Châu Phi", "Châu Nam Cực"),
                    new Quiz("Tinh tinh dùng que để làm gì?", 0, "Chúng chọc que vào tổ mối để bắt mối ăn.", "Bắt mối", "Viết chữ", "Chèo thuyền"),
                },
            },
            new CreatureInfo
            {
                Id = "queen_ant", Name = "Kiến chúa", Group = "Côn trùng – họ Kiến", Habitat = "Tổ kiến dưới đất, trong gỗ, trên cây", Stage = 3,
                DrawTarget = "kiến",
                Facts = new[]
                {
                    "Kiến chúa là con kiến đẻ trứng cho cả tổ; có tổ chỉ có một kiến chúa.",
                    "Kiến chúa có cánh khi bay đi lập tổ mới, sau đó nó tự rụng cánh.",
                    "Có loài kiến chúa sống được hơn 20 năm.",
                    "Kiến báo đường cho nhau bằng mùi hương đặc biệt gọi là pheromone.",
                },
                Quizzes = new[]
                {
                    new Quiz("Nhiệm vụ chính của kiến chúa là gì?", 2, "Kiến chúa đẻ trứng, kiến thợ làm các việc khác.", "Đi kiếm ăn", "Canh cổng tổ", "Đẻ trứng"),
                    new Quiz("Kiến báo đường cho nhau bằng gì?", 0, "Kiến để lại mùi hương trên đường đi.", "Mùi hương", "Tiếng hót", "Ánh đèn"),
                },
            },
            new CreatureInfo
            {
                Id = "vulture", Name = "Kền kền", Group = "Chim săn mồi ăn xác", Habitat = "Đồng cỏ, núi cao, vùng khô", Stage = 4,
                DrawTarget = "kền kền (mô hình nhận dạng 'chim')",
                Facts = new[]
                {
                    "Kền kền ăn xác động vật chết, giúp dọn sạch thiên nhiên và hạn chế dịch bệnh.",
                    "Đầu kền kền ít lông, giúp chúng giữ sạch khi ăn.",
                    "Kền kền lượn hàng giờ nhờ luồng khí nóng bốc lên, gần như không cần vỗ cánh.",
                    "Nhiều loài kền kền đang nguy cấp; ở Việt Nam rất hiếm khi còn thấy chúng ngoài tự nhiên.",
                },
                Quizzes = new[]
                {
                    new Quiz("Kền kền giúp ích cho thiên nhiên thế nào?", 1, "Chúng ăn xác động vật chết, làm sạch môi trường.", "Thụ phấn cho hoa", "Dọn xác động vật chết", "Đào hang cho thỏ"),
                    new Quiz("Nhờ đâu kền kền lượn được rất lâu?", 0, "Khí nóng bốc lên nâng đôi cánh rộng của chúng.", "Luồng khí nóng bốc lên", "Gió từ quạt", "Pin mặt trời"),
                },
            },
        };
    }
}
