using fisola.Content.Locale;
using Terraria.ID;

namespace fisola.Content.Hud
{
    // 먹이주기에 쓰이는 음식 한 종류
    public readonly struct FeedFood
    {
        public readonly string Key;   // 저장용 키 (한 번 정하면 바꾸지 마세요. 바꾸면 기존 저장 기록이 사라집니다)
        public readonly int ItemType; // 인벤토리에서 소모되는 아이템
        public string Name => L.T("food." + Key);  // 화면에 표시할 이름 (번역 표의 food.키)

        public FeedFood(string key, int itemType, string name)
        {
            Key = key;
            ItemType = itemType;
            // name은 참고용 한국어 이름입니다. 실제로 보이는 이름은 번역 표(Strings.tsv)의 food.키 줄입니다.
        }
    }

    // ===== 음식 표 (음식을 추가/변경하려면 여기만 고치면 됩니다) =====
    public static class FeedFoods
    {
        public const int MaxPerFood = 10;        // 같은 음식을 먹일 수 있는 최대 개수
        public const float BonusPerFeed = 0.01f; // 한 개 먹일 때마다 오르는 공격력 (0.01 = 1%)

        // 바닐라 '새우' 아이템 ID (내부 이름 ItemID.Prawn, 게임 내 표시명은 새우)
        public const int ShrimpItemId = 2316;

        // 화면에는 이 순서대로 왼쪽부터 배치됩니다
        public static readonly FeedFood[] All =
        {
            new FeedFood("Starfish", ItemID.Starfish,  "불가사리"),
            new FeedFood("Shrimp",   ShrimpItemId,     "새우"),
            new FeedFood("SharkFin", ItemID.SharkFin,  "상어 지느러미"),
        };
    }
}
