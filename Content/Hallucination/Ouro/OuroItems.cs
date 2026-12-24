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
    public static class EndingRingStats
    {
        public const int Damage = 12, Crit = 6, Defense = 10;
        public const int MeleeSpeed = 10;             // 근접 공격 속도 +10%
        public const int ManaCost = 8;                // 마나 소모량 -8%
        public const int Minions = 1;                 // 소환 칸 +1
        public const int ReviveLifePercent = 40;      // 버틴 뒤의 생명력 (최대치의 %)
        public const int ImmuneTicks = 120;           // 버틴 직후 무적 (60 = 1초)
        public const int PowerDamage = 25;            // 강해진 동안 피해 +25%
        public const int PowerSeconds = 8, PowerSecondsSet = 14;
        public const int CooldownSeconds = 180, CooldownSecondsSet = 120;
    }

    public class EndingRing : LocalizedItem
    {
        public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;

        public override void SetDefaults()
        {
            Item.width = 34;
            Item.height = 34;
            Item.accessory = true;
            Item.defense = EndingRingStats.Defense;
            Item.rare = ItemRarityID.Red;
            Item.value = Item.sellPrice(gold: 30);
        }

        public override void UpdateAccessory(Player player, bool hideVisual)
        {
            player.GetDamage(DamageClass.Generic) += EndingRingStats.Damage / 100f;
            player.GetCritChance(DamageClass.Generic) += EndingRingStats.Crit;
            player.GetAttackSpeed(DamageClass.Melee) += EndingRingStats.MeleeSpeed / 100f;
            player.manaCost -= EndingRingStats.ManaCost / 100f;
            player.maxMinions += EndingRingStats.Minions;
            player.GetModPlayer<EndingRingPlayer>().Equipped = true;
        }

        protected override IEnumerable<(string, Color?)> Tip()
        {
            yield return (L.F("tip.EndingRing.base", EndingRingStats.Damage, EndingRingStats.Crit,
                EndingRingStats.MeleeSpeed, EndingRingStats.ManaCost, EndingRingStats.Minions), null);
            yield return (L.F("tip.EndingRing.revive", EndingRingStats.ReviveLifePercent,
                EndingRingStats.PowerSeconds, EndingRingStats.PowerDamage, EndingRingStats.CooldownSeconds), null);
            bool active = Main.LocalPlayer.GetModPlayer<HalluPlayer>().SetTier == 2;
            yield return (L.F("tip.EndingRing.set", EndingRingStats.CooldownSecondsSet, EndingRingStats.PowerSecondsSet),
                active ? new Color(120, 255, 200) : new Color(140, 150, 170));
            yield return (L.T("tip.EndingRing.flavor"), new Color(255, 220, 160));
        }
    }

    public class EndingRingPlayer : ModPlayer
    {
        public bool Equipped;

        public override void ResetEffects() => Equipped = false;

        public override void PostUpdateEquips()
        {
            if (Player.HasBuff<EndingRingPower>())
                Player.GetDamage(DamageClass.Generic) += EndingRingStats.PowerDamage / 100f;
        }

        public override bool PreKill(double damage, int hitDirection, bool pvp, ref bool playSound, ref bool genDust, ref PlayerDeathReason damageSource)
        {
            if (!Equipped || Player.whoAmI != Main.myPlayer || Player.HasBuff<EndingRingRest>())
                return true;

            bool set = Player.GetModPlayer<HalluPlayer>().SetTier == 2;
            int life = Math.Max(1, Player.statLifeMax2 * EndingRingStats.ReviveLifePercent / 100);
            Player.statLife = life;
            Player.HealEffect(life);
            Player.SetImmuneTimeForAllTypes(EndingRingStats.ImmuneTicks);
            Player.AddBuff(ModContent.BuffType<EndingRingPower>(), 60 * (set ? EndingRingStats.PowerSecondsSet : EndingRingStats.PowerSeconds));
            Player.AddBuff(ModContent.BuffType<EndingRingRest>(), 60 * (set ? EndingRingStats.CooldownSecondsSet : EndingRingStats.CooldownSeconds));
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
            tip = L.Safe("buff.endingPower.tip", EndingRingStats.PowerDamage);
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
