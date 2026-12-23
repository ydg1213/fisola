using System.Collections.Generic;
using System.Collections.ObjectModel;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using fisola.Content.Locale;

namespace fisola.Content.Hallucination
{
    // ================================================================
    //  Slop 세트 (골렘 직후 티어) / Singularity 세트 (문로드 이후 티어). 둘 다 4개 직업 공용.
    //   - Slop: 할루와의 첫 대화 보상으로만 얻음
    //   - Singularity: 고대 조작기에서 Slop 부위 + 루나 파편 4종 + 루미나이트 주괴로 제작
    //     세 부위를 모두 만들면 할루시네이션 퀘스트가 끝납니다.
    //   - 입었을 때의 모습: Items 폴더의 …_Head / _Body / _Legs.png (없으면 아래 LookItem 바닐라 갑옷 모습으로 대신함)
    // ================================================================
    public abstract class HalluArmorPiece : ModItem
    {
        public enum Slot { Head, Body, Legs }

        protected abstract string ImageName { get; }
        protected abstract Slot Part { get; }
        protected abstract int Defense { get; }
        protected abstract int Rarity { get; }
        protected abstract int Price { get; }
        protected abstract int LookItem { get; }          // 입은 모습을 빌려 올 바닐라 갑옷
        protected abstract string TipKey { get; }
        protected abstract object[] TipArgs { get; }
        public abstract bool Singularity { get; }

        public override string Texture => "fisola/Content/Hallucination/Items/" + ImageName;

        EquipType Equip => Part == Slot.Head ? EquipType.Head : Part == Slot.Body ? EquipType.Body : EquipType.Legs;

        // 전용 착용 그림(…_Head / _Body / _Legs.png, 클래스에 [AutoloadEquip] 표시)이 있으면 그 번호, 없으면 -1
        int OwnSlot => EquipLoader.GetEquipSlot(Mod, Name, Equip);

        public override void SetStaticDefaults()
        {
            Item.ResearchUnlockCount = 1;
            // 얼굴 전체를 덮는 투구: 밑의 머리를 그리지 않음
            if (Part == Slot.Head && OwnSlot > 0)
                ArmorIDs.Head.Sets.DrawHead[OwnSlot] = false;
        }

        public override void SetDefaults()
        {
            Item.width = 30;
            Item.height = 30;
            Item.defense = Defense;
            Item.rare = Rarity;
            Item.value = Price;

            // 전용 착용 그림이 있으면 그걸 쓰고, 아직 없으면 바닐라 갑옷의 모습을 빌려 씀
            int own = OwnSlot;
            Item look = new Item(LookItem);
            if (Part == Slot.Head) Item.headSlot = own > 0 ? own : look.headSlot;
            else if (Part == Slot.Body) Item.bodySlot = own > 0 ? own : look.bodySlot;
            else Item.legSlot = own > 0 ? own : look.legSlot;
        }

        public override void ModifyTooltips(List<TooltipLine> tooltips)
        {
            foreach (TooltipLine line in tooltips)
                if (line.Name == "ItemName")
                    line.Text = L.T("item." + ImageName);

            int insert = tooltips.FindIndex(l => l.Name == "Defense");
            var tip = new TooltipLine(Mod, "HalluStats", L.F(TipKey, TipArgs));
            if (insert >= 0) tooltips.Insert(insert + 1, tip);
            else tooltips.Add(tip);

            if (!Singularity)
                tooltips.Add(new TooltipLine(Mod, "HalluFlavor", L.T("tip.slop.flavor")) { OverrideColor = new Color(150, 220, 235) });
        }

        public override bool PreDrawTooltip(ReadOnlyCollection<TooltipLine> lines, ref int x, ref int y)
        {
            if (!FText.TooltipNeedsAtlas(lines))
                return true;
            FText.DrawTooltip(Main.spriteBatch, lines, x, y, Item.rare);
            return false;
        }

        public override void OnCreated(ItemCreationContext context)
        {
            if (Singularity && context is RecipeItemCreationContext && Main.netMode != NetmodeID.Server)
                Main.LocalPlayer.GetModPlayer<HalluPlayer>().MarkCrafted(Part);
        }

        // ---- 세트 판정 ----
        public static bool IsSet<THead, TBody, TLegs>(Item head, Item body, Item legs)
            where THead : ModItem where TBody : ModItem where TLegs : ModItem
        {
            return head.type == ModContent.ItemType<THead>() && body.type == ModContent.ItemType<TBody>() && legs.type == ModContent.ItemType<TLegs>();
        }
    }

    // ================= Slop =================
    public static class SlopStats
    {
        public const int HeadDamage = 8, HeadCrit = 6;
        public const int BodyDamage = 8, BodyMana = 40, BodyMinions = 1;
        public const int LegsDamage = 6, LegsSpeed = 10;
        // 세트 보너스 (들고 있는 무기 종류에 맞춰)
        public const int MeleeSpeed = 12, MeleeDefense = 6, AmmoSave = 25, ManaCost = 15, Minions = 1;
    }

    [AutoloadEquip(EquipType.Head)]
    public class SlopHelmet : HalluArmorPiece
    {
        protected override string ImageName => "SlopHelmet";
        protected override Slot Part => Slot.Head;
        protected override int Defense => 16;
        protected override int Rarity => ItemRarityID.Yellow;
        protected override int Price => Item.sellPrice(gold: 6);
        protected override int LookItem => ItemID.TitaniumHelmet;
        protected override string TipKey => "tip.arm.dmgCrit";
        protected override object[] TipArgs => new object[] { SlopStats.HeadDamage, SlopStats.HeadCrit };
        public override bool Singularity => false;

        public override void UpdateEquip(Player player)
        {
            player.GetDamage(DamageClass.Generic) += SlopStats.HeadDamage / 100f;
            player.GetCritChance(DamageClass.Generic) += SlopStats.HeadCrit;
        }

        public override bool IsArmorSet(Item head, Item body, Item legs) => IsSet<SlopHelmet, SlopBreastplate, SlopLeggings>(head, body, legs);

        public override void UpdateArmorSet(Player player)
        {
            player.setBonus = L.F("set.slop", SlopStats.MeleeSpeed, SlopStats.MeleeDefense, SlopStats.AmmoSave, SlopStats.ManaCost, SlopStats.Minions);
            player.GetModPlayer<HalluPlayer>().SetTier = 1;
        }
    }

    [AutoloadEquip(EquipType.Body)]
    public class SlopBreastplate : HalluArmorPiece
    {
        protected override string ImageName => "SlopBreastplate";
        protected override Slot Part => Slot.Body;
        protected override int Defense => 22;
        protected override int Rarity => ItemRarityID.Yellow;
        protected override int Price => Item.sellPrice(gold: 6);
        protected override int LookItem => ItemID.TitaniumBreastplate;
        protected override string TipKey => "tip.arm.dmgManaMinion";
        protected override object[] TipArgs => new object[] { SlopStats.BodyDamage, SlopStats.BodyMana, SlopStats.BodyMinions };
        public override bool Singularity => false;

        public override void UpdateEquip(Player player)
        {
            player.GetDamage(DamageClass.Generic) += SlopStats.BodyDamage / 100f;
            player.statManaMax2 += SlopStats.BodyMana;
            player.maxMinions += SlopStats.BodyMinions;
        }
    }

    [AutoloadEquip(EquipType.Legs)]
    public class SlopLeggings : HalluArmorPiece
    {
        protected override string ImageName => "SlopLeggings";
        protected override Slot Part => Slot.Legs;
        protected override int Defense => 16;
        protected override int Rarity => ItemRarityID.Yellow;
        protected override int Price => Item.sellPrice(gold: 6);
        protected override int LookItem => ItemID.TitaniumLeggings;
        protected override string TipKey => "tip.arm.dmgSpeed";
        protected override object[] TipArgs => new object[] { SlopStats.LegsDamage, SlopStats.LegsSpeed };
        public override bool Singularity => false;

        public override void UpdateEquip(Player player)
        {
            player.GetDamage(DamageClass.Generic) += SlopStats.LegsDamage / 100f;
            player.moveSpeed += SlopStats.LegsSpeed / 100f;
        }
    }

    // ================= Singularity =================
    public static class SingularityStats
    {
        public const int HeadDamage = 12, HeadCrit = 10;
        public const int BodyDamage = 12, BodyMana = 60, BodyMinions = 2;
        public const int LegsDamage = 9, LegsSpeed = 15, LegsMinions = 1;
        // 세트 보너스 (Slop의 두 배) + 정보 붕괴
        public const int MeleeSpeed = 20, MeleeDefense = 10, AmmoSave = 40, ManaCost = 25, Minions = 2;
        public const int CollapseChance = 12;      // 피해를 줄 때 정보 붕괴가 일어날 확률 (%)
        public const int CollapseDamage = 50;      // 그때 준 피해의 몇 %로 주변을 폭발시키는지
        public const int CollapseCooldown = 30;    // 다시 일어나기까지 (60 = 1초)
        public const float CollapseRadius = 96f;   // 폭발 범위 (픽셀)

        // 제작 재료: 파편 4종 각각 / 루미나이트 주괴
        public static readonly int[] HeadCost = { 3, 8 };
        public static readonly int[] BodyCost = { 5, 16 };
        public static readonly int[] LegsCost = { 4, 12 };
    }

    public abstract class SingularityPiece : HalluArmorPiece
    {
        public override bool Singularity => true;
        protected override int Rarity => ItemRarityID.Purple;
        protected override int Price => Item.sellPrice(gold: 14);
        protected abstract int SlopType { get; }
        protected abstract int[] Cost { get; }

        public override void AddRecipes()
        {
            CreateRecipe()
                .AddIngredient(SlopType)
                .AddIngredient(ItemID.FragmentSolar, Cost[0])
                .AddIngredient(ItemID.FragmentVortex, Cost[0])
                .AddIngredient(ItemID.FragmentNebula, Cost[0])
                .AddIngredient(ItemID.FragmentStardust, Cost[0])
                .AddIngredient(ItemID.LunarBar, Cost[1])
                .AddTile(TileID.LunarCraftingStation)
                .Register();
        }
    }

    [AutoloadEquip(EquipType.Head)]
    public class SingularityHelmet : SingularityPiece
    {
        protected override string ImageName => "SingularityHelmet";
        protected override Slot Part => Slot.Head;
        protected override int Defense => 22;
        protected override int LookItem => ItemID.VortexHelmet;
        protected override string TipKey => "tip.arm.dmgCrit";
        protected override object[] TipArgs => new object[] { SingularityStats.HeadDamage, SingularityStats.HeadCrit };
        protected override int SlopType => ModContent.ItemType<SlopHelmet>();
        protected override int[] Cost => SingularityStats.HeadCost;

        public override void UpdateEquip(Player player)
        {
            player.GetDamage(DamageClass.Generic) += SingularityStats.HeadDamage / 100f;
            player.GetCritChance(DamageClass.Generic) += SingularityStats.HeadCrit;
        }

        public override bool IsArmorSet(Item head, Item body, Item legs) => IsSet<SingularityHelmet, SingularityBreastplate, SingularityLeggings>(head, body, legs);

        public override void UpdateArmorSet(Player player)
        {
            player.setBonus = L.F("set.singularity", SingularityStats.MeleeSpeed, SingularityStats.MeleeDefense, SingularityStats.AmmoSave,
                SingularityStats.ManaCost, SingularityStats.Minions, SingularityStats.CollapseChance, SingularityStats.CollapseDamage);
            player.GetModPlayer<HalluPlayer>().SetTier = 2;
        }
    }

    [AutoloadEquip(EquipType.Body)]
    public class SingularityBreastplate : SingularityPiece
    {
        protected override string ImageName => "SingularityBreastplate";
        protected override Slot Part => Slot.Body;
        protected override int Defense => 30;
        protected override int LookItem => ItemID.VortexBreastplate;
        protected override string TipKey => "tip.arm.dmgManaMinion";
        protected override object[] TipArgs => new object[] { SingularityStats.BodyDamage, SingularityStats.BodyMana, SingularityStats.BodyMinions };
        protected override int SlopType => ModContent.ItemType<SlopBreastplate>();
        protected override int[] Cost => SingularityStats.BodyCost;

        public override void UpdateEquip(Player player)
        {
            player.GetDamage(DamageClass.Generic) += SingularityStats.BodyDamage / 100f;
            player.statManaMax2 += SingularityStats.BodyMana;
            player.maxMinions += SingularityStats.BodyMinions;
        }
    }

    [AutoloadEquip(EquipType.Legs)]
    public class SingularityLeggings : SingularityPiece
    {
        protected override string ImageName => "SingularityLeggings";
        protected override Slot Part => Slot.Legs;
        protected override int Defense => 22;
        protected override int LookItem => ItemID.VortexLeggings;
        protected override string TipKey => "tip.arm.dmgSpeedMinion";
        protected override object[] TipArgs => new object[] { SingularityStats.LegsDamage, SingularityStats.LegsSpeed, SingularityStats.LegsMinions };
        protected override int SlopType => ModContent.ItemType<SlopLeggings>();
        protected override int[] Cost => SingularityStats.LegsCost;

        public override void UpdateEquip(Player player)
        {
            player.GetDamage(DamageClass.Generic) += SingularityStats.LegsDamage / 100f;
            player.moveSpeed += SingularityStats.LegsSpeed / 100f;
            player.maxMinions += SingularityStats.LegsMinions;
        }
    }
}
