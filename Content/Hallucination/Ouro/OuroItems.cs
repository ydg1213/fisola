using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using fisola.Content.Hallucination.Boss;
using fisola.Content.Hallucination.Restore;
using fisola.Content.Locale;

namespace fisola.Content.Hallucination.Ouro
{
    // 우로보로스의 보물 꾸러미 (전문가 이상)
    public class OuroborosBag : FisolaBossBag
    {
        protected override int BossType => ModContent.NPCType<Ouroboros>();
        protected override (int, int)[] Contents => new[]
        {
            (ModContent.ItemType<OuroRing>(), 1),
            (ModContent.ItemType<DeadEndPath>(), OuroQuest.PathCost),
        };
    }

    // [끝없이 막힌 길] 우로보로스가 떨어뜨리는 재료
    public class DeadEndPath : LocalizedItem
    {
        public override void SetStaticDefaults() => Item.ResearchUnlockCount = 25;

        public override void SetDefaults()
        {
            Item.width = 30;
            Item.height = 30;
            Item.maxStack = Item.CommonMaxStack;
            Item.rare = ItemRarityID.Purple;
            Item.value = Item.sellPrice(silver: 60);
        }

        protected override IEnumerable<(string, Color?)> Tip() { yield return (L.T("tip.DeadEndPath"), new Color(225, 190, 150)); }
    }

    // [두 번째 계단 - 끝없이 이어진 길] 퀘스트 아이템
    public class SecondStep : LocalizedItem
    {
        public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;

        public override void SetDefaults()
        {
            Item.width = 36;
            Item.height = 32;
            Item.maxStack = 1;
            Item.rare = ItemRarityID.Purple;
            Item.value = 0;
        }

        protected override IEnumerable<(string, Color?)> Tip() { yield return (L.T("tip.SecondStep"), new Color(255, 220, 160)); }

        public override void AddRecipes() =>
            CreateRecipe()
                .AddIngredient<DeadEndPath>(OuroQuest.PathCost)
                .AddIngredient(ItemID.SoulofLight, OuroQuest.SoulCost)
                .AddIngredient(ItemID.SoulofNight, OuroQuest.SoulCost)
                .AddTile(TileID.LunarCraftingStation)
                .AddCondition(new Condition(Mod.GetLocalization("Conditions.OuroQuest"),
                    () => OuroQuest.Met(Main.LocalPlayer) && !OuroQuest.Done(Main.LocalPlayer)))
                .Register();
    }

    // [허무의 부름] 우로보로스 소환 아이템 (써도 사라지지 않음)
    public class VoidCall : LocalizedItem
    {
        public override void SetStaticDefaults()
        {
            Item.ResearchUnlockCount = 1;
            ItemID.Sets.SortingPriorityBossSpawns[Type] = 12;
        }

        public override void SetDefaults()
        {
            Item.width = 34;
            Item.height = 34;
            Item.maxStack = 1;
            Item.rare = ItemRarityID.Red;
            Item.useAnimation = 45;
            Item.useTime = 45;
            Item.useStyle = ItemUseStyleID.HoldUp;
            Item.consumable = false;
        }

        public override bool CanUseItem(Player player) => !NPC.AnyNPCs(ModContent.NPCType<Ouroboros>());

        public override bool? UseItem(Player player)
        {
            if (player.whoAmI == Main.myPlayer)
                Ouroboros.Summon(player, false);
            return true;
        }

        protected override IEnumerable<(string, Color?)> Tip() { yield return (L.T("tip.VoidCall"), new Color(225, 190, 150)); }

        public override void AddRecipes() =>
            CreateRecipe()
                .AddIngredient<HumanSoul>(OuroQuest.CallCost)
                .AddIngredient<MachineWish>(OuroQuest.CallCost)
                .AddIngredient(ItemID.Vertebrae, OuroQuest.CallCost)
                .AddTile(TileID.LunarCraftingStation)
                .AddCondition(new Condition(Mod.GetLocalization("Conditions.OuroMet"), () => OuroQuest.Met(Main.LocalPlayer)))
                .Register();
    }

    // ================================================================
    //  [끝나는 고리] 장신구 - 두 번째 계단의 보답
    //   - 항상: 피해·치명타 증가, 방어력, 근접 공격 속도·마나 소모량·소환 칸
    //   - 죽을 피해를 한 번 버티고, 잠시 더 강해짐 (재사용 대기 있음)
    //   - 싱귤래리티 세트와 함께: 대기 시간이 짧아지고, 강해지는 시간이 길어짐
    // ================================================================
    public sealed class RingTier
    {
        public int Damage, Crit, Defense;
        public int MeleeSpeed;                  // 근접 공격 속도 +%
        public int ManaCost;                    // 마나 소모량 -%
        public int Minions;                     // 소환 칸
        public int ReviveLifePercent;           // 버틴 뒤의 생명력 (최대치의 %)
        public int ImmuneTicks;                 // 버틴 직후 무적 (60 = 1초)
        public int PowerDamage;                 // 강해진 동안 피해 +%
        public int PowerSeconds, PowerSecondsSet;         // Set = 싱귤래리티 세트와 함께
        public int CooldownSeconds, CooldownSecondsSet;
        public int PassionMax;                  // 적을 때릴 때마다 피해 +1%, 쌓이는 한도(%). 0이면 없음
    }

    public static class EndingRingStats
    {
        // 끝나는 고리
        public static readonly RingTier Ring = new RingTier
        {
            Damage = 12, Crit = 6, Defense = 10,
            MeleeSpeed = 10, ManaCost = 8, Minions = 1,
            ReviveLifePercent = 40, ImmuneTicks = 120,
            PowerDamage = 25, PowerSeconds = 8, PowerSecondsSet = 14,
            CooldownSeconds = 180, CooldownSecondsSet = 120,
        };

        // 경계 없는 고리 (네 번째 계단의 보상)
        public static readonly RingTier Boundless = new RingTier
        {
            Damage = 16, Crit = 10, Defense = 16,
            MeleeSpeed = 15, ManaCost = 12, Minions = 2,
            ReviveLifePercent = 60, ImmuneTicks = 150,
            PowerDamage = 35, PowerSeconds = 12, PowerSecondsSet = 18,
            CooldownSeconds = 120, CooldownSecondsSet = 90,
            PassionMax = 10,
        };

        public const int PassionGap = 8;        // 열정이 한 번 차오른 뒤 다시 차오를 때까지 (60 = 1초)
        public const int PassionHold = 180;     // 이만큼 적을 때리지 못하면 식음
    }

    public class EndingRing : LocalizedItem
    {
        // 강화판(Sea/SeaSteps.cs의 BoundlessRing)이 바꾸는 것
        protected virtual RingTier Stats => EndingRingStats.Ring;
        protected virtual string FlavorKey => "tip.EndingRing.flavor";

        public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;

        public override void SetDefaults()
        {
            Item.width = 34;
            Item.height = 34;
            Item.accessory = true;
            Item.defense = Stats.Defense;
            Item.rare = ItemRarityID.Red;
            Item.value = Item.sellPrice(gold: 30);
        }

        public override void UpdateAccessory(Player player, bool hideVisual)
        {
            player.GetDamage(DamageClass.Generic) += Stats.Damage / 100f;
            player.GetCritChance(DamageClass.Generic) += Stats.Crit;
            player.GetAttackSpeed(DamageClass.Melee) += Stats.MeleeSpeed / 100f;
            player.manaCost -= Stats.ManaCost / 100f;
            player.maxMinions += Stats.Minions;
            player.GetModPlayer<EndingRingPlayer>().Tier = Stats;
        }

        // 끝나는 고리와 강화판은 함께 장착할 수 없음
        public override bool CanAccessoryBeEquippedWith(Item equippedItem, Item incomingItem, Player player) =>
            !(equippedItem.ModItem is EndingRing && incomingItem.ModItem is EndingRing);

        protected override IEnumerable<(string, Color?)> Tip()
        {
            yield return (L.F("tip.EndingRing.base", Stats.Damage, Stats.Crit,
                Stats.MeleeSpeed, Stats.ManaCost, Stats.Minions), null);
            yield return (L.F("tip.EndingRing.revive", Stats.ReviveLifePercent,
                Stats.PowerSeconds, Stats.PowerDamage, Stats.CooldownSeconds), null);
            if (Stats.PassionMax > 0)
                yield return (L.F("tip.BoundlessRing.passion", Stats.PassionMax, EndingRingStats.PassionHold / 60), new Color(255, 170, 130));
            bool active = Main.LocalPlayer.GetModPlayer<HalluPlayer>().SetTier == 2;
            yield return (L.F("tip.EndingRing.set", Stats.CooldownSecondsSet, Stats.PowerSecondsSet),
                active ? new Color(120, 255, 200) : new Color(140, 150, 170));
            yield return (L.T(FlavorKey), new Color(255, 220, 160));
        }
    }

    public class EndingRingPlayer : ModPlayer
    {
        public RingTier Tier;                                          // 장착 중인 단계 (없으면 null)
        public int PowerDamage { get; private set; } = EndingRingStats.Ring.PowerDamage;    // 마지막으로 버텼을 때의 단계를 따름
        int passion, passionGap, passionHold;

        public override void ResetEffects() => Tier = null;

        public override void PostUpdateEquips()
        {
            if (Player.HasBuff<EndingRingPower>())
                Player.GetDamage(DamageClass.Generic) += PowerDamage / 100f;

            if (passionGap > 0)
                passionGap--;
            if (Tier == null || Tier.PassionMax == 0 || --passionHold <= 0)
                passion = 0;
            Player.GetDamage(DamageClass.Generic) += passion / 100f;
        }

        // 경계 없는 고리: 때릴수록 열정이 차오름
        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (Tier == null || Tier.PassionMax == 0)
                return;
            passionHold = EndingRingStats.PassionHold;
            if (passionGap > 0 || passion >= Tier.PassionMax)
                return;
            passionGap = EndingRingStats.PassionGap;
            passion++;
        }

        public override bool PreKill(double damage, int hitDirection, bool pvp, ref bool playSound, ref bool genDust, ref PlayerDeathReason damageSource)
        {
            if (Tier == null || Player.whoAmI != Main.myPlayer || Player.HasBuff<EndingRingRest>())
                return true;

            bool set = Player.GetModPlayer<HalluPlayer>().SetTier == 2;
            PowerDamage = Tier.PowerDamage;
            int life = Math.Max(1, Player.statLifeMax2 * Tier.ReviveLifePercent / 100);
            Player.statLife = life;
            Player.HealEffect(life);
            Player.SetImmuneTimeForAllTypes(Tier.ImmuneTicks);
            Player.AddBuff(ModContent.BuffType<EndingRingPower>(), 60 * (set ? Tier.PowerSecondsSet : Tier.PowerSeconds));
            Player.AddBuff(ModContent.BuffType<EndingRingRest>(), 60 * (set ? Tier.CooldownSecondsSet : Tier.CooldownSeconds));
            playSound = genDust = false;

            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = -0.2f }, Player.Center);
            for (int i = 0; i < 48; i++)
            {
                Vector2 dir = (MathHelper.TwoPi * i / 48f).ToRotationVector2();
                Dust d = Dust.NewDustPerfect(Player.Center + dir * 60f, DustID.GoldFlame, -dir * 3f, 0, default, 1.6f);
                d.noGravity = true;
            }
            return false;
        }
    }

    // 끝나는 고리로 버틴 뒤 강해진 동안
    public class EndingRingPower : ModBuff
    {
        public override void SetStaticDefaults() => Main.buffNoSave[Type] = true;

        public override void ModifyBuffText(ref string buffName, ref string tip, ref int rare)
        {
            buffName = L.Safe("buff.endingPower.name");
            tip = L.Safe("buff.endingPower.tip", Main.gameMenu ? EndingRingStats.Ring.PowerDamage : Main.LocalPlayer.GetModPlayer<EndingRingPlayer>().PowerDamage);
        }
    }

    // 다시 버틸 수 있을 때까지의 대기. 월드를 나갔다 와도, 간호사에게 가도 사라지지 않음
    public class EndingRingRest : ModBuff
    {
        public override void SetStaticDefaults()
        {
            Main.debuff[Type] = true;
            Main.persistentBuff[Type] = true;
            BuffID.Sets.NurseCannotRemoveDebuff[Type] = true;
        }

        public override void ModifyBuffText(ref string buffName, ref string tip, ref int rare)
        {
            buffName = L.Safe("buff.endingRest.name");
            tip = L.Safe("buff.endingRest.tip");
        }
    }
}
