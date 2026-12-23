using System.Collections.Generic;
using System.Collections.ObjectModel;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using fisola.Content.Locale;

namespace fisola.Content.Hallucination.Boss
{
    // 'Slop' - 시대의 벽 소환 아이템 (써도 사라지지 않음). 할루시네이션 퀘스트를 마친 뒤 할루가 줍니다.
    public class SlopSummon : ModItem
    {
        public override string Texture => "fisola/Content/Hallucination/Boss/SlopSummon";

        public override void SetStaticDefaults()
        {
            Item.ResearchUnlockCount = 1;
            ItemID.Sets.SortingPriorityBossSpawns[Type] = 12;
        }

        public override void SetDefaults()
        {
            Item.width = 36;
            Item.height = 36;
            Item.maxStack = 1;
            Item.rare = ItemRarityID.Red;
            Item.useAnimation = 45;
            Item.useTime = 45;
            Item.useStyle = ItemUseStyleID.HoldUp;
            Item.consumable = false;
        }

        public override bool CanUseItem(Player player) =>
            !NPC.AnyNPCs(ModContent.NPCType<WallOfEra>());

        public override bool? UseItem(Player player)
        {
            if (player.whoAmI != Main.myPlayer)
                return true;
            int type = ModContent.NPCType<WallOfEra>();
            SoundEngine.PlaySound(SoundID.Roar, player.Center);
            if (Main.netMode != NetmodeID.MultiplayerClient)
                NPC.SpawnOnPlayer(player.whoAmI, type);
            else
                NetMessage.SendData(MessageID.SpawnBossUseLicenseStartEvent, number: player.whoAmI, number2: type);
            return true;
        }

        public override void ModifyTooltips(List<TooltipLine> tooltips)
        {
            foreach (TooltipLine line in tooltips)
                if (line.Name == "ItemName")
                    line.Text = L.T("item.SlopSummon");
            tooltips.Add(new TooltipLine(Mod, "SlopSummonTip", L.T("tip.slopSummon")) { OverrideColor = new Color(150, 220, 235) });
        }

        public override bool PreDrawTooltip(ReadOnlyCollection<TooltipLine> lines, ref int x, ref int y)
        {
            if (!FText.TooltipNeedsAtlas(lines))
                return true;
            FText.DrawTooltip(Main.spriteBatch, lines, x, y, Item.rare);
            return false;
        }
    }
}
