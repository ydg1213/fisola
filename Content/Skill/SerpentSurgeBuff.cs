using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace fisola.Content.Skill
{
    public class SerpentSurgeBuff : ModBuff
    {
        // 바닐라 아이콘 사용 (나중에 직접 만든 이미지로 바꾸려면 이 줄을 지우고 SerpentSurgeBuff.png를 넣으세요)
        public override string Texture => "Terraria/Images/Buff_" + BuffID.Wrath;

        public override void SetStaticDefaults()
        {
            Main.debuff[Type] = false;
            Main.buffNoSave[Type] = true;
        }
    }
}