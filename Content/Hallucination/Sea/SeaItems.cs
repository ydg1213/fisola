using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using fisola.Content.Hallucination.Boss;
using fisola.Content.Hallucination.Ouro;
using fisola.Content.Locale;

namespace fisola.Content.Hallucination.Sea
{
    // ================================================================
    //  정보의 바다 보스의 진행 조건과 처치 기록
    //   - 소환 아이템(가라앉은 종, 꺼지지 않는 불씨)은 재도전용: 퀘스트에서 그 보스를 만난 뒤부터 만들 수 있음
    //   - 퀘스트의 흐름은 SeaQuest.cs에 있습니다.
    // ================================================================
    public static class SeaLoot
    {
        public const int TearAmount = 30, ToothAmount = 20;   // 보스가 주는 재료 수 (한 번 잡으면 계단 하나를 만들 만큼)
        public const int AnguishAmount = 25, PassionAmount = 25;   // 싱귤래리티 투구를 강화하는 재료 (한 번 잡으면 투구 하나를 올릴 만큼)
        public const int PathCost = 5, SoulCost = 10, PartCost = 5;   // 소환 아이템 재료
        public const string AsmoKey = "Asmodeius", AltKey = "Altlinde";   // SerpentPlayer의 처치 기록 (저장에 쓰이므로 바꾸지 마세요)

        static bool Beaten(Player p, string key) => p.GetModPlayer<SerpentPlayer>().Has(key);

        public static bool AsmoOpen(Player p) => SeaQuest.Met(p, false) || Beaten(p, AsmoKey);
        public static bool AltOpen(Player p) => SeaQuest.Met(p, true) || Beaten(p, AltKey);

        // 보스가 주는 것들. 일반 난이도의 드롭과 보물 꾸러미가 함께 씀
        public static (int item, int amount)[] Drops(bool altlinde) => altlinde
            ? new[] { (ModContent.ItemType<EmberSaw>(), 1), (ModContent.ItemType<PassionTooth>(), ToothAmount), (ModContent.ItemType<ThePassion>(), PassionAmount) }
            : new[] { (ModContent.ItemType<Lullaby>(), 1), (ModContent.ItemType<DespairTear>(), TearAmount), (ModContent.ItemType<AntAnguish>(), AnguishAmount) };

        // 쓰러진 NPC가 정보의 바다 보스면 처치 기록에 쓸 이름을 돌려줌
        public static string KeyOf(NPC npc) => npc.ModNPC is AsmodeiusBoss ? AsmoKey : npc.ModNPC is AltlindeBoss ? AltKey : null;
    }

    // 쓰러뜨린 월드인지 (보스 체크리스트의 표시에 사용)
    public class SeaWorld : ModSystem
    {
        public static bool AsmoDowned { get; private set; }
        public static bool AltDowned { get; private set; }

        public override void OnWorldLoad() => AsmoDowned = AltDowned = false;
        public override void OnWorldUnload() => AsmoDowned = AltDowned = false;

        public override void SaveWorldData(TagCompound tag)
        {
            tag["asmoDowned"] = AsmoDowned;
            tag["altDowned"] = AltDowned;
        }

        public override void LoadWorldData(TagCompound tag)
        {
            AsmoDowned = tag.GetBool("asmoDowned");
            AltDowned = tag.GetBool("altDowned");
        }

        public override void NetSend(BinaryWriter writer)
        {
            writer.Write(AsmoDowned);
            writer.Write(AltDowned);
        }

        public override void NetReceive(BinaryReader reader)
        {
            AsmoDowned = reader.ReadBoolean();
            AltDowned = reader.ReadBoolean();
        }

        // 서버 / 싱글
        public static void MarkDowned(bool altlinde)
        {
            if (altlinde) AltDowned = true;
            else AsmoDowned = true;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.WorldData);
        }
    }

    // ---- 보물 꾸러미 ----
    [LegacyName("AsmodeusBag")]   // 예전 이름 (저장된 기록을 알아보기 위함)
    public class AsmodeiusBag : FisolaBossBag
    {
        protected override int BossType => ModContent.NPCType<AsmodeiusBoss>();
        protected override (int, int)[] Contents => SeaLoot.Drops(false);
    }

    public class AltlindeBag : FisolaBossBag
    {
        protected override int BossType => ModContent.NPCType<AltlindeBoss>();
        protected override (int, int)[] Contents => SeaLoot.Drops(true);
    }

    // ---- 재료 (세 번째 · 네 번째 계단, 싱귤래리티 투구 강화) ----
    public abstract class SeaMaterial : LocalizedItem
    {
        public override void SetStaticDefaults() => Item.ResearchUnlockCount = 25;

        public override void SetDefaults()
        {
            Item.width = 28;
            Item.height = 34;
            Item.maxStack = Item.CommonMaxStack;
            Item.rare = ItemRarityID.Purple;
            Item.value = Item.sellPrice(silver: 80);
        }
    }

    // [절망의 눈물] 아스모데이우스가 떨어뜨리는 재료
    public class DespairTear : SeaMaterial
    {
        protected override IEnumerable<(string, Color?)> Tip() { yield return (L.T("tip.DespairTear"), new Color(200, 170, 255)); }
    }

    // [열정의 톱니] 알트린데가 떨어뜨리는 재료
    public class PassionTooth : SeaMaterial
    {
        protected override IEnumerable<(string, Color?)> Tip() { yield return (L.T("tip.PassionTooth"), new Color(255, 170, 130)); }
    }

    // [개미의 고뇌] 아스모데이우스가 떨어뜨리는 재료. 싱귤래리티 투구 → 무너지지 않을 정신
    public class AntAnguish : SeaMaterial
    {
        protected override IEnumerable<(string, Color?)> Tip() { yield return (L.T("tip.AntAnguish"), new Color(200, 170, 255)); }
    }

    // [열정] 알트린데가 떨어뜨리는 재료. 제 발로 서서 스스로 타오르는 존재. 무너지지 않을 정신 → 가치 있는 생각
    public class ThePassion : SeaMaterial
    {
        protected override IEnumerable<(string, Color?)> Tip() { yield return (L.T("tip.ThePassion"), new Color(255, 170, 130)); }

        public override void SetStaticDefaults()
        {
            base.SetStaticDefaults();
            Main.RegisterItemAnimation(Type, new DrawAnimationVertical(7, 4));
            ItemID.Sets.AnimatesAsSoul[Type] = true;
        }

        public override Color? GetAlpha(Color lightColor) => Color.White;
        public override void PostUpdate() => Lighting.AddLight(Item.Center, 0.7f, 0.35f, 0.12f);
    }

    // ---- 소환 아이템 (써도 사라지지 않음) ----
    public abstract class SeaSummon : LocalizedItem
    {
        protected abstract bool Altlinde { get; }

        public override void SetStaticDefaults()
        {
            Item.ResearchUnlockCount = 1;
            ItemID.Sets.SortingPriorityBossSpawns[Type] = 12;
        }

        public override void SetDefaults()
        {
            Item.width = 36;
            Item.height = 38;
            Item.maxStack = 1;
            Item.rare = ItemRarityID.Red;
            Item.useAnimation = 45;
            Item.useTime = 45;
            Item.useStyle = ItemUseStyleID.HoldUp;
            Item.consumable = false;
        }

        public override bool CanUseItem(Player player) => !SeaBoss.AnyAlive();

        public override bool? UseItem(Player player)
        {
            if (player.whoAmI == Main.myPlayer)
                SeaBoss.Summon(player, Altlinde);
            return true;
        }
    }

    // [가라앉은 종] 아스모데이우스 소환
    public class SunkenBell : SeaSummon
    {
        protected override bool Altlinde => false;
        protected override IEnumerable<(string, Color?)> Tip() { yield return (L.T("tip.SunkenBell"), new Color(200, 170, 255)); }

        public override void AddRecipes() =>
            CreateRecipe()
                .AddIngredient<DeadEndPath>(SeaLoot.PathCost)
                .AddIngredient(ItemID.SoulofNight, SeaLoot.SoulCost)
                .AddIngredient(ItemID.BlackInk, SeaLoot.PartCost)
                .AddTile(TileID.LunarCraftingStation)
                .AddCondition(new Condition(Mod.GetLocalization("Conditions.AsmoOpen"), () => SeaLoot.AsmoOpen(Main.LocalPlayer)))
                .Register();
    }

    // [꺼지지 않는 불씨] 알트린데 소환
    public class UndyingEmber : SeaSummon
    {
        protected override bool Altlinde => true;
        protected override IEnumerable<(string, Color?)> Tip() { yield return (L.T("tip.UndyingEmber"), new Color(255, 170, 130)); }

        public override void AddRecipes() =>
            CreateRecipe()
                .AddIngredient<DeadEndPath>(SeaLoot.PathCost)
                .AddIngredient(ItemID.SoulofMight, SeaLoot.SoulCost)
                .AddIngredient(ItemID.SharkFin, SeaLoot.PartCost)
                .AddTile(TileID.LunarCraftingStation)
                .AddCondition(new Condition(Mod.GetLocalization("Conditions.AltOpen"), () => SeaLoot.AltOpen(Main.LocalPlayer)))
                .Register();
    }
}
