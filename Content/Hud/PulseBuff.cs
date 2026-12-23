using fisola.Content.Locale;
using Terraria;
using Terraria.ModLoader;

namespace fisola.Content.Hud
{
    // 맥동의 진주: 검기를 10회 적중시키면 받는 버프 (아이콘: PulseBuff.png)
    // 실제 효과(체력 재생, 회복 물약 효과 증가)는 PearlPlayer에서 이 버프가 있는지 보고 적용합니다.
    public class PulseBuff : ModBuff
    {
        public override void SetStaticDefaults()
        {
            Main.buffNoSave[Type] = true; // 월드를 나가면 사라지게
        }

        // 이름/설명을 코드에서 직접 지정 (hjson에 따로 적지 않아도 됨)
        public override void ModifyBuffText(ref string buffName, ref string tip, ref int rare)
        {
            buffName = L.Safe("buff.pulse.name");   // 게임 기본 글꼴로 그려지므로 그 글꼴에 없는 글자면 영어로 표시
            tip = L.Safe("buff.pulse.tip", (int)((PearlTable.PulseHealMult - 1f) * 100));
        }
    }
}
