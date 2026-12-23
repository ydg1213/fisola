using System;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using fisola.Content.Hud;
using fisola.Content.Quest;

namespace fisola.Content.Gauge
{
    public class EnergyPlayer : ModPlayer
    {
        // ===== 조정하기 쉬운 숫자들 =====
        public const int MaxEnergy = 4;     // 게이지 칸 수 (이미지도 4칸 기준)
        public const int ChargeTicks = 300; // 한 칸 차오르는 시간 (60 = 1초, 300 = 5초)
        public const int BoostedChargeTicks = 240; // 패시브 [조류의 맥동]을 얻은 뒤 (4초)

        public int Energy;      // 현재 채워진 칸 수
        public int ChargeTimer; // 다음 칸까지 진행도

        public bool Has(int amount) => Energy >= amount;

        // 다른 스킬에서도 쓸 수 있게 일부만 소모하는 함수도 만들어 둠
        public bool TrySpend(int amount)
        {
            if (Energy < amount)
                return false;
            Energy -= amount;
            return true;
        }

        public void SpendAll()
        {
            Energy = 0;
            ChargeTimer = 0;
        }

        public override void PostUpdate()
        {
            if (Player.whoAmI != Main.myPlayer)
                return;

            if (Energy >= MaxEnergy)
            {
                ChargeTimer = 0;
                return;
            }

            int needed = Player.GetModPlayer<QuestPlayer>().IsDone(QuestLine.Leviathan) ? BoostedChargeTicks : ChargeTicks;

            // 시간의 진주를 장착하면 충전 시간이 줄어듦
            needed = Math.Max(1, (int)(needed * Player.GetModPlayer<PearlPlayer>().EnergyChargeMultiplier));

            ChargeTimer++;
            if (ChargeTimer >= needed)
            {
                ChargeTimer = 0;
                Energy++;
            }
        }

        public override void SaveData(TagCompound tag)
        {
            tag["energy"] = Energy;
        }

        public override void LoadData(TagCompound tag)
        {
            Energy = Math.Clamp(tag.GetInt("energy"), 0, MaxEnergy);
        }
    }
}