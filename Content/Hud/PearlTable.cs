using System;
using Terraria;
using Terraria.ID;
using fisola.Content.Locale;

namespace fisola.Content.Hud
{
    // 진주가 주는 효과 (우주의 진주는 앞의 네 가지를 한꺼번에 가짐)
    [Flags]
    public enum PearlEffect
    {
        None = 0,
        Giant = 1 << 0,       // 거대
        Pulse = 1 << 1,       // 맥동
        Accuracy = 1 << 2,    // 적중
        Swift = 1 << 3,       // 신속
        Discovery = 1 << 4,   // 발견
        Regen = 1 << 5,       // 재생
        Resistance = 1 << 6,  // 저항
        Defense = 1 << 7,     // 방어
        Time = 1 << 8,        // 시간
    }

    public class PearlInfo
    {
        public string Key;                       // 저장용 키 (바꾸지 마세요). 번역 표의 pearl.(Key).name / .desc / .unlock 줄과 연결됨
        public object[] DescArgs = Array.Empty<object>();    // 설명 문장의 {0}, {1}... 자리에 들어갈 값
        public object[] UnlockArgs = Array.Empty<object>();  // 해금 조건 문장의 {0}... 자리에 들어갈 값
        public string Name => L.T($"pearl.{Key}.name");
        public string Description => L.F($"pearl.{Key}.desc", DescArgs);   // 줄바꿈은 \n
        public string UnlockText => L.F($"pearl.{Key}.unlock", UnlockArgs); // 해금 조건 설명
        public PearlEffect Effects;
        public Func<PearlPlayer, bool> IsMet;    // 해금 조건 검사
        public Func<PearlPlayer, string> Progress; // 진행도 문구 (없으면 null)
    }

    // ===== 진주 표 (밸런스는 여기만 고치면 됩니다) =====
    public static class PearlTable
    {
        public const int Count = 10;
        public const int SlotsPerSocket = 5;

        // 위쪽 소켓은 0~4번(1~5번 진주), 아래쪽 소켓은 5~9번(6~10번 진주)
        public static int SocketOf(int pearlIndex) => pearlIndex < SlotsPerSocket ? 0 : 1;

        // --- 1 거대 ---
        public const float GiantRangeMult = 1.4f;       // 검기 크기/범위 배율
        public const float GiantDamage = 0.08f;         // 공격력 +8%
        public const float GiantAttackSpeed = -0.08f;   // 공격속도 -8%

        // --- 2 맥동 ---
        public const int PulseHitsRequired = 10;        // 이만큼 검기가 적중하면 버프
        public const int PulseBuffTicks = 600;          // 버프 지속시간 (60 = 1초)
        public const float PulseHealMult = 1.5f;        // 회복 물약 효과 배율
        public const int PulseRegen = 4;                // 체력 재생 (2 = 초당 1)

        // --- 3 적중 ---
        public const float HomingRange = 450f;          // 유도 감지 거리 (픽셀)
        public const float HomingTurn = 0.10f;          // 방향을 꺾는 정도 (클수록 강한 유도)

        // --- 4 신속 ---
        public const float SwiftMoveSpeed = 0.20f;      // 이동속도 +20%
        public const float SwiftAttackSpeed = 0.12f;    // 공격속도 +12%

        // --- 6 발견 ---
        public const float DiscoveryLuck = 0.1f;

        // --- 7 재생 ---
        public const int RegenBonus = 2;                // 체력 재생 (2 = 초당 1)

        // --- 9 방어 ---
        public const int DefenseBonus = 80;

        // --- 10 시간 ---
        public const float TimeChargeMult = 0.7f;       // 게이지 충전 시간 배율 (0.7 = 30% 빨라짐)

        // --- 해금 조건 수치 ---
        public const int MeleeRequired = 10;                         // 근거리 무기 종류 수
        public static readonly long ArmsSpendRequired = Item.buyPrice(gold: 10);
        public const int MaxLifeRequired = 400;
        public const float DaysRequired = 20f;

        public static readonly PearlInfo[] All =
        {
            // 이름·설명·해금 조건 문장은 번역 표(Content/Lang/Strings.tsv)의 pearl.(Key).… 줄에 있습니다.
            new PearlInfo
            {
                Key = "Giant",
                DescArgs = new object[] { (int)((GiantRangeMult - 1f) * 100), (int)(GiantDamage * 100), (int)(-GiantAttackSpeed * 100) },
                UnlockArgs = new object[] { MeleeRequired },
                Effects = PearlEffect.Giant,
                IsMet = p => p.MeleeObtainedCount >= MeleeRequired,
                Progress = p => L.F("prog.kinds", Math.Min(p.MeleeObtainedCount, MeleeRequired), MeleeRequired),
            },
            new PearlInfo
            {
                Key = "Pulse",
                DescArgs = new object[] { PulseHitsRequired, PulseBuffTicks / 60 },
                Effects = PearlEffect.Pulse,
                IsMet = p => p.Beat("Deerclops", NPC.downedDeerclops),
            },
            new PearlInfo
            {
                Key = "Accuracy",
                Effects = PearlEffect.Accuracy,
                IsMet = p => p.ArmsDealerSpent >= ArmsSpendRequired,
                Progress = p => L.F("prog.gold", Math.Min(p.ArmsDealerSpent, ArmsSpendRequired) / 10000f),
            },
            new PearlInfo
            {
                Key = "Swift",
                DescArgs = new object[] { (int)(SwiftMoveSpeed * 100), (int)(SwiftAttackSpeed * 100) },
                Effects = PearlEffect.Swift,
                IsMet = p => p.HasCrafted(ItemID.TerrasparkBoots),
            },
            new PearlInfo
            {
                Key = "Cosmos",
                Effects = PearlEffect.Giant | PearlEffect.Pulse | PearlEffect.Accuracy | PearlEffect.Swift,
                IsMet = p => p.IsUnlocked(0) && p.IsUnlocked(1) && p.IsUnlocked(2) && p.IsUnlocked(3) && p.Beat("MoonLord", NPC.downedMoonlord),
            },

            new PearlInfo
            {
                Key = "Discovery",
                Effects = PearlEffect.Discovery,
                IsMet = p => p.VisitedOcean,
            },
            new PearlInfo
            {
                Key = "Regen",
                UnlockArgs = new object[] { MaxLifeRequired },
                Effects = PearlEffect.Regen,
                IsMet = p => p.Player.statLifeMax >= MaxLifeRequired,
                Progress = p => $"{Math.Min(p.Player.statLifeMax, MaxLifeRequired)}/{MaxLifeRequired}",
            },
            new PearlInfo
            {
                Key = "Resistance",
                Effects = PearlEffect.Resistance,
                IsMet = p => p.HasCrafted(ItemID.AnkhShield),
            },
            new PearlInfo
            {
                Key = "Defense",
                DescArgs = new object[] { DefenseBonus },
                Effects = PearlEffect.Defense,
                IsMet = p => p.HasCrafted(ItemID.TurtleHelmet) && p.HasCrafted(ItemID.TurtleScaleMail) && p.HasCrafted(ItemID.TurtleLeggings),
                Progress = p => L.F("prog.pieces", (p.HasCrafted(ItemID.TurtleHelmet) ? 1 : 0) + (p.HasCrafted(ItemID.TurtleScaleMail) ? 1 : 0) + (p.HasCrafted(ItemID.TurtleLeggings) ? 1 : 0)),
            },
            new PearlInfo
            {
                Key = "Time",
                DescArgs = new object[] { (int)Math.Round((1f / TimeChargeMult - 1f) * 100) },
                UnlockArgs = new object[] { (int)DaysRequired },
                Effects = PearlEffect.Time,
                IsMet = p => p.DaysSpent >= DaysRequired,
                Progress = p => L.F("prog.days", Math.Min(p.DaysSpent, DaysRequired), (int)DaysRequired),
            },
        };
    }
}
