using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using fisola.Content.Locale;

namespace fisola.Content.Hallucination.Boss
{
    // ================================================================
    //  시대의 핵 (Core of the Era) - 시대의 벽이 떨어뜨리는 장신구 (문로드 이후, 4개 직업 공용)
    //   - 항상: 피해 +10%, 치명타 +6%, 방어력 +6
    //   - 들고 있는 무기 종류에 맞춰 추가 효과
    //   - 적을 때리면 깃털 3개가 날아가 그 적을 쫓아감 (재사용 대기 있음)
    //   그림: Boss 폴더의 EraCore.png (없으면 임시로 바닐라 '천체 조개껍데기' 그림)
    // ================================================================
    // 장신구 한 단계의 수치. 강화판(벽을 넘어서)은 같은 능력에 수치만 다릅니다.
    public sealed class EraTier
    {
        public int Damage, Crit, Defense;
        public int MeleeSpeed, MeleeDefense;
        public int RangedCrit, AmmoSave;
        public int Mana, ManaCost;
        public int Minions, Sentries;
        public int FeatherDamage;               // 깃털 하나의 기본 피해 (모든 피해 증가가 적용됨)
        public int FeatherCount, FeatherCooldown;   // 60 = 1초
        public int LowEndurance, LowRegen;      // 생명력이 절반 아래일 때: 받는 피해 -%, 생명력 재생 (2 = 초당 1). 0이면 없음
    }

    public static class EraCoreStats
    {
        // 시대의 핵
        public static readonly EraTier Core = new EraTier
        {
            Damage = 10, Crit = 6, Defense = 6,
            MeleeSpeed = 12, MeleeDefense = 6,
            RangedCrit = 8, AmmoSave = 20,
            Mana = 60, ManaCost = 10,
            Minions = 1, Sentries = 1,
            FeatherDamage = 110, FeatherCount = 3, FeatherCooldown = 75,
        };

        // 벽을 넘어서 (세 번째 계단의 보상)
        public static readonly EraTier Beyond = new EraTier
        {
            Damage = 14, Crit = 9, Defense = 12,
            MeleeSpeed = 16, MeleeDefense = 10,
            RangedCrit = 12, AmmoSave = 30,
            Mana = 100, ManaCost = 15,
            Minions = 2, Sentries = 1,
            FeatherDamage = 200, FeatherCount = 5, FeatherCooldown = 60,
            LowEndurance = 12, LowRegen = 10,
        };
    }

    public class EraCore : ModItem
    {
        const string Own = "fisola/Content/Hallucination/Boss/EraCore";
        public override string Texture => ModContent.HasAsset(Own) ? Own : "Terraria/Images/Item_" + ItemID.CelestialShell;

        // 강화판(Sea/SeaSteps.cs의 BeyondWall)이 바꾸는 것
        protected virtual EraTier Stats => EraCoreStats.Core;
        protected virtual string FlavorKey => "tip.eraCore.flavor";

        public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;

        public override void SetDefaults()
        {
            Item.width = 32;
            Item.height = 32;
            Item.accessory = true;
            Item.defense = Stats.Defense;
            Item.rare = ItemRarityID.Red;
            Item.expert = false;
            Item.value = Item.sellPrice(gold: 20);
        }

        public override void UpdateAccessory(Player player, bool hideVisual)
        {
            player.GetDamage(DamageClass.Generic) += Stats.Damage / 100f;
            player.GetCritChance(DamageClass.Generic) += Stats.Crit;
            player.GetModPlayer<EraCorePlayer>().Tier = Stats;
        }

        // 시대의 핵과 강화판은 함께 장착할 수 없음
        public override bool CanAccessoryBeEquippedWith(Item equippedItem, Item incomingItem, Player player) =>
            !(equippedItem.ModItem is EraCore && incomingItem.ModItem is EraCore);

        public override void ModifyTooltips(List<TooltipLine> tooltips)
        {
            foreach (TooltipLine line in tooltips)
                if (line.Name == "ItemName")
                    line.Text = L.T("item." + Name);
            EraTier s = Stats;
            int insert = tooltips.FindIndex(l => l.Name == "Defense");
            var lines = new List<TooltipLine> { new TooltipLine(Mod, "EraCore0", L.F("tip.eraCore.base", s.Damage, s.Crit)) };
            string role = L.F("tip.eraCore.role", s.MeleeSpeed, s.MeleeDefense, s.RangedCrit,
                s.AmmoSave, s.Mana, s.ManaCost, s.Minions, s.Sentries);
            string[] parts = role.Split('\n');
            for (int i = 0; i < parts.Length; i++)
                lines.Add(new TooltipLine(Mod, "EraCoreRole" + i, parts[i]) { OverrideColor = i == 0 ? new Color(255, 215, 120) : (Color?)null });
            lines.Add(new TooltipLine(Mod, "EraCore2", L.F("tip.eraCore.feather", s.FeatherCount)));
            if (s.LowEndurance > 0)
                lines.Add(new TooltipLine(Mod, "EraCoreLow", L.F("tip.BeyondWall.low", s.LowEndurance, s.LowRegen / 2)) { OverrideColor = new Color(200, 170, 255) });
            lines.Add(new TooltipLine(Mod, "EraCore3", L.T(FlavorKey)) { OverrideColor = new Color(150, 220, 235) });
            if (insert >= 0) tooltips.InsertRange(insert + 1, lines);
            else tooltips.AddRange(lines);
        }

        public override bool PreDrawTooltip(ReadOnlyCollection<TooltipLine> lines, ref int x, ref int y)
        {
            if (!FText.TooltipNeedsAtlas(lines))
                return true;
            FText.DrawTooltip(Main.spriteBatch, lines, x, y, Item.rare);
            return false;
        }
    }

    public class EraCorePlayer : ModPlayer
    {
        public EraTier Tier;      // 장착 중인 단계 (없으면 null)
        int featherCooldown;

        public override void ResetEffects() => Tier = null;

        public override void PostUpdateEquips()
        {
            if (featherCooldown > 0)
                featherCooldown--;
            if (Tier == null)
                return;
            if (Tier.LowEndurance > 0 && Player.statLife < Player.statLifeMax2 / 2)
            {
                Player.endurance += Tier.LowEndurance / 100f;
                Player.lifeRegen += Tier.LowRegen;
            }

            Item held = Player.HeldItem;
            if (held == null || held.IsAir || held.damage <= 0)
                return;
            DamageClass dc = held.DamageType;
            if (dc.CountsAsClass(DamageClass.Summon))
            {
                Player.maxMinions += Tier.Minions;
                Player.maxTurrets += Tier.Sentries;
            }
            else if (dc.CountsAsClass(DamageClass.Magic))
            {
                Player.statManaMax2 += Tier.Mana;
                Player.manaCost -= Tier.ManaCost / 100f;
            }
            else if (dc.CountsAsClass(DamageClass.Ranged))
                Player.GetCritChance(DamageClass.Ranged) += Tier.RangedCrit;
            else if (dc.CountsAsClass(DamageClass.Melee))
            {
                Player.GetAttackSpeed(DamageClass.Melee) += Tier.MeleeSpeed / 100f;
                Player.statDefense += Tier.MeleeDefense;
            }
        }

        public override bool CanConsumeAmmo(Item weapon, Item ammo)
        {
            if (Tier != null && weapon.DamageType.CountsAsClass(DamageClass.Ranged) && Main.rand.Next(100) < Tier.AmmoSave)
                return false;
            return true;
        }

        public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone) => TryFeathers(target);

        public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (proj.type != ModContent.ProjectileType<EraFeather>())
                TryFeathers(target);
        }

        void TryFeathers(NPC target)
        {
            if (Tier == null || featherCooldown > 0 || Player.whoAmI != Main.myPlayer || !target.CanBeChasedBy())
                return;
            featherCooldown = Tier.FeatherCooldown;
            int damage = (int)Player.GetTotalDamage(DamageClass.Generic).ApplyTo(Tier.FeatherDamage);
            SoundEngine.PlaySound(SoundID.Item32 with { Volume = 0.6f, Pitch = 0.3f }, Player.Center);
            for (int i = 0; i < Tier.FeatherCount; i++)
            {
                Vector2 vel = new Vector2(0, -9f).RotatedBy(MathHelper.ToRadians(35f * (i - (Tier.FeatherCount - 1) / 2f)));
                Projectile.NewProjectile(Player.GetSource_FromThis(), Player.Center, vel,
                    ModContent.ProjectileType<EraFeather>(), damage, 2f, Player.whoAmI, target.whoAmI);
            }
        }
    }

    // 장신구가 날리는 아군 깃털: 잠깐 퍼졌다가 목표를 쫓아감
    public class EraFeather : ModProjectile
    {
        public override string Texture => "fisola/Content/Hallucination/Boss/WallFeather";

        public override void SetDefaults()
        {
            Projectile.width = 14;
            Projectile.height = 14;
            Projectile.friendly = true;
            Projectile.hostile = false;
            Projectile.DamageType = DamageClass.Generic;
            Projectile.penetrate = 1;
            Projectile.timeLeft = 150;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = -1;
        }

        public override void AI()
        {
            Projectile.localAI[0]++;
            NPC target = Main.npc[(int)Projectile.ai[0]];
            if (!target.CanBeChasedBy())
            {
                target = null;
                float best = 700f;
                foreach (NPC n in Main.ActiveNPCs)
                    if (n.CanBeChasedBy() && Vector2.Distance(n.Center, Projectile.Center) < best)
                    {
                        best = Vector2.Distance(n.Center, Projectile.Center);
                        target = n;
                        Projectile.ai[0] = n.whoAmI;
                    }
            }
            if (Projectile.localAI[0] > 12 && target != null)
            {
                Vector2 want = (target.Center - Projectile.Center).SafeNormalize(Vector2.Zero) * 18f;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, want, 0.12f);
            }
            else
                Projectile.velocity *= 0.96f;

            Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;
            Lighting.AddLight(Projectile.Center, 0.4f, 0.55f, 0.6f);
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D tex = TextureAssets.Projectile[Type].Value;
            Main.EntitySpriteDraw(tex, Projectile.Center - Main.screenPosition, null, new Color(200, 245, 255) * 0.95f,
                Projectile.rotation, tex.Size() / 2f, 0.8f, SpriteEffects.None, 0);
            return false;
        }
    }
}
