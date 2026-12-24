using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;
using fisola.Content.Locale;

namespace fisola.Content.Hallucination.Boss
{
    // ================================================================
    //  이 모드의 보스(시대의 벽, 우로보로스)가 함께 쓰는 것들
    // ================================================================

    // 멀티: 소환되는 순간의 인원수에 맞춰 체력을 조금씩 늘림 (모든 난이도)
    //  싸우는 도중 누가 들어오거나 나가도 체력은 바뀌지 않습니다.
    public static class BossLife
    {
        const float PerExtraPlayer = 0.2f;    // 소환할 때 접속해 있던 사람이 한 명 늘 때마다 체력 +20% (2명 1.2배, 3명 1.4배, 4명 1.6배)

        public static int For(int life, int players) => (int)Math.Round(life * (1.0 + (double)PerExtraPlayer * (players - 1)));

        // ModNPC.OnSpawn에서 부름 (서버 / 싱글)
        public static void ApplyOnSpawn(NPC npc)
        {
            int players = 0;
            foreach (Player p in Main.ActivePlayers)
                players++;
            if (players > 1)
                npc.life = npc.lifeMax = For(npc.lifeMax, players);
        }

        // SendExtraAI / ReceiveExtraAI에서 부름 (받는 쪽은 체력을 스스로 계산하지 않음)
        public static void Send(NPC npc, BinaryWriter writer)
        {
            writer.Write(npc.lifeMax);
            writer.Write(npc.life);
        }

        public static void Receive(NPC npc, BinaryReader reader)
        {
            npc.lifeMax = reader.ReadInt32();
            npc.life = reader.ReadInt32();
        }
    }

    // 전리품 규칙: 전문가 이상은 보물 꾸러미, 일반은 참여한 플레이어마다 바로 드롭
    public static class BossDrops
    {
        public static void Add(NPCLoot loot, int bag, params (int item, int amount)[] drops)
        {
            loot.Add(ItemDropRule.BossBag(bag));   // 전문가·마스터에서만, 때린 사람마다 하나씩
            foreach (var d in drops)
            {
                var normal = new LeadingConditionRule(new Conditions.NotExpert());
                normal.OnSuccess(new DropPerPlayerOnThePlayer(d.item, 1, d.amount, d.amount, null));
                loot.Add(normal);
            }
        }
    }

    // 이름과 설명을 번역 표에서 가져오는 아이템의 공통 부분
    //  item.(클래스 이름) = 이름, Tip() = 설명 줄들
    public abstract class LocalizedItem : ModItem
    {
        protected virtual string NameKey => "item." + Name;
        protected virtual IEnumerable<(string text, Color? color)> Tip() { yield break; }

        public override void ModifyTooltips(List<TooltipLine> tooltips)
        {
            foreach (TooltipLine line in tooltips)
                if (line.Name == "ItemName")
                    line.Text = L.T(NameKey) + (Item.stack > 1 ? $" ({Item.stack})" : "");
            int n = 0;
            foreach (var (text, color) in Tip())
                foreach (string s in text.Split('\n'))
                    tooltips.Add(new TooltipLine(Mod, Name + n++, s) { OverrideColor = color });
        }

        public override bool PreDrawTooltip(ReadOnlyCollection<TooltipLine> lines, ref int x, ref int y)
        {
            if (!FText.TooltipNeedsAtlas(lines))
                return true;
            FText.DrawTooltip(Main.spriteBatch, lines, x, y, Item.rare);
            return false;
        }
    }

    // 보물 꾸러미 (우클릭으로 열기)
    public abstract class FisolaBossBag : LocalizedItem
    {
        protected abstract int BossType { get; }
        protected abstract (int item, int amount)[] Contents { get; }

        public override void SetStaticDefaults()
        {
            Item.ResearchUnlockCount = 3;
            ItemID.Sets.BossBag[Type] = true;
        }

        public override void SetDefaults()
        {
            Item.width = 36;
            Item.height = 34;
            Item.maxStack = Item.CommonMaxStack;
            Item.consumable = true;
            Item.rare = ItemRarityID.Purple;
            Item.expert = true;
        }

        public override bool CanRightClick() => true;

        public override void ModifyItemLoot(ItemLoot itemLoot)
        {
            foreach (var c in Contents)
                itemLoot.Add(ItemDropRule.Common(c.item, 1, c.amount, c.amount));
            itemLoot.Add(ItemDropRule.CoinsBasedOnNPCValue(BossType));
        }

        public override Color? GetAlpha(Color lightColor) => Color.Lerp(lightColor, Color.White, 0.4f);

        public override void PostUpdate() => Lighting.AddLight(Item.Center, 0.4f, 0.4f, 0.5f);

        protected override IEnumerable<(string, Color?)> Tip() { yield return (L.T("tip.bossBag"), null); }
    }

    // 시대의 벽의 꾸러미: 시대의 핵
    public class WallOfEraBag : FisolaBossBag
    {
        public override string Texture => "fisola/Content/Hallucination/Boss/WallOfEraBag";
        protected override int BossType => ModContent.NPCType<WallOfEra>();
        protected override (int, int)[] Contents => new[] { (ModContent.ItemType<EraCore>(), 1) };
    }
}
