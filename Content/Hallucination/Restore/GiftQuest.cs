using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using fisola.Content.Dialogue;
using fisola.Content.Locale;

namespace fisola.Content.Hallucination.Restore
{
    // ================================================================
    //  선물 퀘스트 [첫 계단] - 플레이어마다 저장
    //   열리는 조건: 결말에서 2·3번을 골랐거나, 1·4번을 고른 뒤 복구 퀘스트를 마침
    //   1) 스폰 지점의 피솔라에게 말을 걸면 시작 (2번째 대사는 고른 선택지에 따라 다름)
    //   2) 문로드 이후 보스에서 [인간의 영혼]과 [기계의 소망]이 모두 떨어지기 시작
    //   3) 혼란의 뇌(또는 조직 표본 60) + 인간의 영혼 25 + 기계의 소망 25 → 고대 조작기에서 [첫 계단] 제작
    //   4) 피솔라: "이제 이걸 가져다 주자!" → 할루에게 말을 걸면 [새 시대의 친구] 지급
    // ================================================================
    public static class GiftQuest
    {
        public const int SoulCost = 25, WishCost = 25;
        public const int TissueCost = 60;   // 혼란의 뇌 대신 넣을 수 있는 조직 표본

        // 대화 Id (저장 기록에 쓰이므로 바꾸지 마세요)
        public const string StartedId = "Gift_Started";   // 퀘스트를 받음
        public const string MadeId = "Gift_Made";         // 첫 계단을 만듦
        public const string CraftedTalkId = "Gift_Crafted";
        public const string HaluId = "Gift_Halu";         // 할루에게 선물함 (완료)

        static bool Seen(Player p, string id) => p.GetModPlayer<DialoguePlayer>().Seen(id);

        // 퀘스트가 열렸는지
        public static bool Eligible(Player p)
        {
            int c = HaluChoicePlayer.ChoiceOf(p);
            if (c == 1 || c == 2) return true;
            if (c == RestoreQuest.Slop.Choice) return RestoreQuest.Slop.IsDone(p);
            if (c == RestoreQuest.Worship.Choice) return RestoreQuest.Worship.IsDone(p);
            return false;
        }

        // 두 번째 대사 갈래: true = 영혼이 있다 / 숭배 후 복구, false = 영혼이 없다 / 슬롭 후 복구
        public static bool SoulSide(Player p)
        {
            int c = HaluChoicePlayer.ChoiceOf(p);
            return c == 2 || c == RestoreQuest.Worship.Choice;
        }

        public static bool CanStart(Player p, bool soulSide) =>
            !Seen(p, StartedId) && Eligible(p) && SoulSide(p) == soulSide && !RestoreQuest.HaluGoneFor(p);

        public static bool Started(Player p) => Seen(p, StartedId);
        public static bool Made(Player p) => Seen(p, MadeId);
        public static bool Done(Player p) => Seen(p, HaluId);

        public static void Start(Player p)
        {
            p.GetModPlayer<DialoguePlayer>().MarkSeen(StartedId);
            FText.Chat(L.T("gift.start"), new Color(130, 235, 255));
            SoundEngine.PlaySound(SoundID.MenuOpen);
        }

        // 할루에게 첫 계단을 건넴 → 새 시대의 친구
        public static void Give(Player p)
        {
            int step = ModContent.ItemType<FirstStep>();
            for (int i = 0; i < 58; i++)
                if (p.inventory[i].type == step)
                {
                    p.inventory[i].stack--;
                    if (p.inventory[i].stack <= 0) p.inventory[i].TurnToAir();
                    break;
                }
            p.QuickSpawnItem(p.GetSource_GiftOrReward(), ModContent.ItemType<NewEraFriend>());
            FText.Chat(L.T("msg.gotNewEraFriend"), Color.Gold);
            SoundEngine.PlaySound(SoundID.AchievementComplete);
        }
    }

    // [첫 계단] 퀘스트 아이템. 그림: 이 폴더의 FirstStep.png (없으면 임시로 바닐라 '대리석 블럭' 그림)
    public class FirstStep : ModItem
    {
        const string Own = "fisola/Content/Hallucination/Restore/FirstStep";
        public override string Texture => ModContent.HasAsset(Own) ? Own : "Terraria/Images/Item_" + ItemID.MarbleBlock;

        public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;

        public override void SetDefaults()
        {
            Item.width = 34;
            Item.height = 27;
            Item.maxStack = 1;
            Item.rare = ItemRarityID.Purple;
            Item.value = 0;
        }

        public override void ModifyTooltips(List<TooltipLine> tooltips)
        {
            foreach (TooltipLine line in tooltips)
                if (line.Name == "ItemName")
                    line.Text = L.T("item.FirstStep");
            tooltips.Add(new TooltipLine(Mod, "FirstStep0", L.T("tip.firstStep")) { OverrideColor = new Color(255, 220, 160) });
        }

        public override void OnCreated(ItemCreationContext context)
        {
            if (context is RecipeItemCreationContext && Main.netMode != NetmodeID.Server)
                Main.LocalPlayer.GetModPlayer<DialoguePlayer>().MarkSeen(GiftQuest.MadeId);
        }

        public override void AddRecipes()
        {
            // 퀘스트를 받았고 아직 선물하지 않은 사람만 만들 수 있음
            Condition quest = new Condition(Mod.GetLocalization("Conditions.GiftQuest"),
                () => GiftQuest.Started(Main.LocalPlayer) && !GiftQuest.Done(Main.LocalPlayer));
            Register(ItemID.BrainOfConfusion, 1, quest);
            Register(ItemID.TissueSample, GiftQuest.TissueCost, quest);
        }

        void Register(int brain, int amount, Condition quest) =>
            CreateRecipe()
                .AddIngredient(brain, amount)
                .AddIngredient<HumanSoul>(GiftQuest.SoulCost)
                .AddIngredient<MachineWish>(GiftQuest.WishCost)
                .AddTile(TileID.LunarCraftingStation)
                .AddCondition(quest)
                .Register();
    }

    // ================================================================
    //  [새 시대의 친구] 장신구 (문로드 이후)
    //   - 항상: 피해·치명타 증가, 방어력, 생명력 재생, 공격받으면 주변 적을 혼란 (혼란의 뇌 효과)
    //   - 싱귤래리티 세트와 함께: 받는 피해 감소, 최대 생명력, 정보 붕괴가 더 자주·더 세게
    //  그림: 이 폴더의 NewEraFriend.png (없으면 임시로 바닐라 '혼란의 뇌' 그림)
    // ================================================================
    public static class NewEraFriendStats
    {
        public const int Damage = 8, Crit = 5, Defense = 8, LifeRegen = 4;   // LifeRegen 4 = 초당 2
        // 싱귤래리티 세트와 함께
        public const int Endurance = 10;        // 받는 피해 -10%
        public const int MaxLife = 50;
        public const int CollapseChance = 12;   // 정보 붕괴 확률 +12% (세트 기본 12% → 24%)
        public const int CollapseDamage = 30;   // 붕괴 피해 +30% (세트 기본 50% → 80%)
    }

    public class NewEraFriend : ModItem
    {
        const string Own = "fisola/Content/Hallucination/Restore/NewEraFriend";
        public override string Texture => ModContent.HasAsset(Own) ? Own : "Terraria/Images/Item_" + ItemID.BrainOfConfusion;

        public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;

        public override void SetDefaults()
        {
            Item.width = 32;
            Item.height = 35;
            Item.accessory = true;
            Item.defense = NewEraFriendStats.Defense;
            Item.rare = ItemRarityID.Red;
            Item.value = Item.sellPrice(gold: 25);
        }

        public override void UpdateAccessory(Player player, bool hideVisual)
        {
            player.GetDamage(DamageClass.Generic) += NewEraFriendStats.Damage / 100f;
            player.GetCritChance(DamageClass.Generic) += NewEraFriendStats.Crit;
            player.lifeRegen += NewEraFriendStats.LifeRegen;
            player.brainOfConfusionItem = Item;
            player.GetModPlayer<NewEraFriendPlayer>().Equipped = true;
        }

        public override void ModifyTooltips(List<TooltipLine> tooltips)
        {
            foreach (TooltipLine line in tooltips)
                if (line.Name == "ItemName")
                    line.Text = L.T("item.NewEraFriend");
            int insert = tooltips.FindIndex(l => l.Name == "Defense");
            insert = insert < 0 ? tooltips.Count : insert + 1;
            var lines = new List<TooltipLine>();
            string[] baseLines = L.F("tip.newEraFriend.base", NewEraFriendStats.Damage, NewEraFriendStats.Crit, NewEraFriendStats.LifeRegen / 2).Split('\n');
            for (int i = 0; i < baseLines.Length; i++)
                lines.Add(new TooltipLine(Mod, "NewEraFriend" + i, baseLines[i]));
            bool active = Main.LocalPlayer.GetModPlayer<HalluPlayer>().SetTier == 2;
            string[] setLines = L.F("tip.newEraFriend.set", NewEraFriendStats.Endurance, NewEraFriendStats.MaxLife,
                NewEraFriendStats.CollapseChance, NewEraFriendStats.CollapseDamage).Split('\n');
            for (int i = 0; i < setLines.Length; i++)
                lines.Add(new TooltipLine(Mod, "NewEraFriendSet" + i, setLines[i])
                {
                    OverrideColor = active ? new Color(120, 255, 200) : new Color(140, 150, 170),
                });
            tooltips.InsertRange(insert, lines);
        }
    }

    public class NewEraFriendPlayer : ModPlayer
    {
        public bool Equipped;

        // 싱귤래리티 세트와 함께 착용 중인지 (HalluPlayer의 정보 붕괴가 참고)
        public bool WithSingularity => Equipped && Player.GetModPlayer<HalluPlayer>().SetTier == 2;

        public override void ResetEffects() => Equipped = false;

        public override void PostUpdateEquips()
        {
            if (!WithSingularity)
                return;
            Player.endurance += NewEraFriendStats.Endurance / 100f;
            Player.statLifeMax2 += NewEraFriendStats.MaxLife;
        }
    }
}
