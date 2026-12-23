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
    public static class EraCoreStats
    {
        public const int Damage = 10, Crit = 6, Defense = 6;
        public const int MeleeSpeed = 12, MeleeDefense = 6;
        public const int RangedCrit = 8, AmmoSave = 20;
        public const int Mana = 60, ManaCost = 10;
        public const int Minions = 1, Sentries = 1;
        public const int FeatherDamage = 110;    // 깃털 하나의 기본 피해 (모든 피해 증가가 적용됨)
        public const int FeatherCount = 3;
        public const int FeatherCooldown = 75;   // 60 = 1초
    }

    public class EraCore : ModItem
    {
        const string Own = "fisola/Content/Hallucination/Boss/EraCore";
        public override string Texture => ModContent.HasAsset(Own) ? Own : "Terraria/Images/Item_" + ItemID.CelestialShell;

        public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;

        public override void SetDefaults()
        {
            Item.width = 32;
            Item.height = 32;
            Item.accessory = true;
            Item.defense = EraCoreStats.Defense;
            Item.rare = ItemRarityID.Red;
            Item.expert = false;
            Item.value = Item.sellPrice(gold: 20);
        }

        public override void UpdateAccessory(Player player, bool hideVisual)
        {
            player.GetDamage(DamageClass.Generic) += EraCoreStats.Damage / 100f;
            player.GetCritChance(DamageClass.Generic) += EraCoreStats.Crit;
            player.GetModPlayer<EraCorePlayer>().Equipped = true;
        }

        public override void ModifyTooltips(List<TooltipLine> tooltips)
        {
            foreach (TooltipLine line in tooltips)
                if (line.Name == "ItemName")
                    line.Text = L.T("item.EraCore");
            int insert = tooltips.FindIndex(l => l.Name == "Defense");
            var lines = new List<TooltipLine> { new TooltipLine(Mod, "EraCore0", L.F("tip.eraCore.base", EraCoreStats.Damage, EraCoreStats.Crit)) };
            string role = L.F("tip.eraCore.role", EraCoreStats.MeleeSpeed, EraCoreStats.MeleeDefense, EraCoreStats.RangedCrit,
                EraCoreStats.AmmoSave, EraCoreStats.Mana, EraCoreStats.ManaCost, EraCoreStats.Minions, EraCoreStats.Sentries);
            string[] parts = role.Split('\n');
            for (int i = 0; i < parts.Length; i++)
                lines.Add(new TooltipLine(Mod, "EraCoreRole" + i, parts[i]) { OverrideColor = i == 0 ? new Color(255, 215, 120) : (Color?)null });
            lines.Add(new TooltipLine(Mod, "EraCore2", L.F("tip.eraCore.feather", EraCoreStats.FeatherCount)));
            lines.Add(new TooltipLine(Mod, "EraCore3", L.T("tip.eraCore.flavor")) { OverrideColor = new Color(150, 220, 235) });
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
        public bool Equipped;
        int featherCooldown;

        public override void ResetEffects() => Equipped = false;

        public override void PostUpdateEquips()
        {
            if (featherCooldown > 0)
                featherCooldown--;
            if (!Equipped)
                return;

            Item held = Player.HeldItem;
            if (held == null || held.IsAir || held.damage <= 0)
                return;
            DamageClass dc = held.DamageType;
            if (dc.CountsAsClass(DamageClass.Summon))
            {
                Player.maxMinions += EraCoreStats.Minions;
                Player.maxTurrets += EraCoreStats.Sentries;
            }
            else if (dc.CountsAsClass(DamageClass.Magic))
            {
                Player.statManaMax2 += EraCoreStats.Mana;
                Player.manaCost -= EraCoreStats.ManaCost / 100f;
            }
            else if (dc.CountsAsClass(DamageClass.Ranged))
                Player.GetCritChance(DamageClass.Ranged) += EraCoreStats.RangedCrit;
            else if (dc.CountsAsClass(DamageClass.Melee))
            {
                Player.GetAttackSpeed(DamageClass.Melee) += EraCoreStats.MeleeSpeed / 100f;
                Player.statDefense += EraCoreStats.MeleeDefense;
            }
        }

        public override bool CanConsumeAmmo(Item weapon, Item ammo)
        {
            if (Equipped && weapon.DamageType.CountsAsClass(DamageClass.Ranged) && Main.rand.Next(100) < EraCoreStats.AmmoSave)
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
            if (!Equipped || featherCooldown > 0 || Player.whoAmI != Main.myPlayer || !target.CanBeChasedBy())
                return;
            featherCooldown = EraCoreStats.FeatherCooldown;
            int damage = (int)Player.GetTotalDamage(DamageClass.Generic).ApplyTo(EraCoreStats.FeatherDamage);
            SoundEngine.PlaySound(SoundID.Item32 with { Volume = 0.6f, Pitch = 0.3f }, Player.Center);
            for (int i = 0; i < EraCoreStats.FeatherCount; i++)
            {
                Vector2 vel = new Vector2(0, -9f).RotatedBy(MathHelper.ToRadians(-35f + 35f * i));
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
