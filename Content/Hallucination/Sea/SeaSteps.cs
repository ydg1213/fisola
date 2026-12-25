using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using fisola.Content.Hallucination.Boss;
using fisola.Content.Hallucination.Ouro;
using fisola.Content.Locale;

namespace fisola.Content.Hallucination.Sea
{
    // 할루시네이션의 새 친구들에게 건네는 계단
    public abstract class SeaStep : LocalizedItem
    {
        protected abstract Color TipColor { get; }
        public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;

        public override void SetDefaults()
        {
            Item.width = 38;
            Item.height = 38;
            Item.maxStack = 1;
            Item.rare = ItemRarityID.Purple;
        }

        protected override IEnumerable<(string, Color?)> Tip() { yield return (L.T("tip." + Name), TipColor); }
    }

    // [세 번째 계단 - 모두 내려놓지 않는] → 아스모데이우스
    public class ThirdStep : SeaStep
    {
        protected override Color TipColor => new Color(200, 170, 255);

        // 악마의 제단 / 진홍 제단. 제단을 모두 부순 월드를 위해 고대 조작기에서도 만들 수 있음
        public override void AddRecipes()
        {
            var quest = new Condition(Mod.GetLocalization("Conditions.ThirdStep"), () => SeaQuest.CanCraftThird(Main.LocalPlayer));
            foreach (int tile in new int[] { TileID.DemonAltar, TileID.LunarCraftingStation })
                CreateRecipe()
                    .AddIngredient<DespairTear>(SeaQuest.TearCost)
                    .AddTile(tile)
                    .AddCondition(quest)
                    .Register();
        }
    }

    // [네 번째 계단 - 경계 없음] → 알트린데
    public class FourthStep : SeaStep
    {
        protected override Color TipColor => new Color(255, 170, 130);

        public override void AddRecipes() =>
            CreateRecipe()
                .AddIngredient<PassionTooth>(SeaQuest.ToothCost)
                .AddRecipeGroup(RecipeGroupID.IronBar, SeaQuest.IronCost)       // 철 또는 납
                .AddIngredient(ItemID.LunarBar, SeaQuest.LuminiteCost)
                .AddTile(TileID.LunarCraftingStation)
                .AddCondition(new Condition(Mod.GetLocalization("Conditions.FourthStep"), () => SeaQuest.CanCraftFourth(Main.LocalPlayer)))
                .Register();
    }

    // ================================================================
    //  [벽을 넘어서] 시대의 핵의 강화판 (아스모데이우스가 바꿔 줌)
    //   수치는 Boss/EraCore.cs의 EraCoreStats.Beyond에 있습니다.
    // ================================================================
    public class BeyondWall : EraCore
    {
        public override string Texture => SeaBoss.Dir + "BeyondWall";
        protected override EraTier Stats => EraCoreStats.Beyond;
        protected override string FlavorKey => "tip.BeyondWall.flavor";
    }

    // ================================================================
    //  [경계 없는 고리] 끝나는 고리의 강화판 (알트린데가 바꿔 줌)
    //   수치는 Ouro/OuroItems.cs의 EndingRingStats.Boundless에 있습니다.
    // ================================================================
    public class BoundlessRing : EndingRing
    {
        public override string Texture => SeaBoss.Dir + "BoundlessRing";
        protected override RingTier Stats => EndingRingStats.Boundless;
        protected override string FlavorKey => "tip.BoundlessRing.flavor";
    }
}
