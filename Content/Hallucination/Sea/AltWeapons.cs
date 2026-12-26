using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using fisola.Content.Hallucination.Boss;
using fisola.Content.Skill;

namespace fisola.Content.Hallucination.Sea
{
    // ================================================================
    //  [식지 않는 톱날] 알트린데의 무기
    //   네 형태 모두 '파고들어 갈아낸다'는 움직임을 쓰고, 맞은 적에게 불을 붙입니다.
    // ================================================================
    public abstract class EmberSawWeapon : ShiftWeapon
    {
        protected override string FlavorKey => "tip.EmberSaw.flavor";
        protected override Color FlavorColor => new Color(255, 170, 130);
    }

    // 맞은 적에게 지옥불을 붙이는 탄
    public abstract class EmberShot : SeaShot
    {
        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone) => target.AddBuff(BuffID.OnFire3, 180);
    }

    // ----- 근접: 대검을 크게 휘두르고, 휘두를 때마다 불의 검기를 날림 -----
    public class EmberSaw : EmberSawWeapon
    {
        int side = 1;     // 위에서 아래로, 아래에서 위로 번갈아 휘두름
        protected override int NextForm => ModContent.ItemType<EmberSawRanged>();
        protected override int TopPrefix => SerpentForm.PrefixGodly;   // 검을 탄으로 그리는 무기에는 Legendary가 붙지 않음

        protected override void SetForm()
        {
            Item.damage = 640;
            Item.DamageType = DamageClass.Melee;
            Item.useTime = Item.useAnimation = 22;
            Item.useStyle = ItemUseStyleID.Shoot;
            Item.noUseGraphic = true;
            Item.UseSound = SoundID.Item71 with { Pitch = -0.3f, Volume = 0.8f };
            Item.shoot = ModContent.ProjectileType<EmberSlash>();
            Item.shootSpeed = 1f;
        }

        public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
        {
            float aim = (Main.MouseWorld - player.MountedCenter).ToRotation();
            side = -side;
            Projectile.NewProjectile(source, player.MountedCenter, Vector2.Zero, type, damage, knockback, player.whoAmI, aim, side, Math.Max(8, player.itemAnimationMax));
            return false;
        }
    }

    // ----- 원거리: 적에게 닿으면 느려지며 파고드는 톱날 -----
    public class EmberSawRanged : EmberSawWeapon
    {
        protected override int NextForm => ModContent.ItemType<EmberSawMagic>();
        protected override int TopPrefix => SerpentForm.PrefixUnreal;

        protected override void SetForm()
        {
            Item.damage = 195;
            Item.DamageType = DamageClass.Ranged;
            Item.useTime = Item.useAnimation = 9;
            Item.useStyle = ItemUseStyleID.Shoot;
            Item.UseSound = SoundID.Item23 with { Pitch = 0.2f, Volume = 0.6f };
            Item.shoot = ModContent.ProjectileType<EmberDisc>();
            Item.shootSpeed = EmberDisc.Speed;
        }

        public override Vector2? HoldoutOffset() => new Vector2(-10f, 2f);

        public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
        {
            Projectile.NewProjectile(source, position, velocity.RotatedByRandom(0.05), type, damage, knockback, player.whoAmI);
            return false;
        }
    }

    // ----- 마법: 커서 자리에서 솟구치는 불기둥 -----
    public class EmberSawMagic : EmberSawWeapon
    {
        protected override int NextForm => ModContent.ItemType<EmberSawSummon>();
        protected override int TopPrefix => SerpentForm.PrefixMythical;

        protected override void SetForm()
        {
            Item.damage = 415;
            Item.DamageType = DamageClass.Magic;
            Item.mana = 18;
            Item.useTime = Item.useAnimation = 24;
            Item.useStyle = ItemUseStyleID.HoldUp;
            Item.UseSound = SoundID.Item34 with { Pitch = -0.1f };
            Item.shoot = ModContent.ProjectileType<EmberPillar>();
            Item.shootSpeed = 1f;
        }

        public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
        {
            Projectile.NewProjectile(source, Main.MouseWorld, Vector2.Zero, type, damage, knockback, player.whoAmI);
            return false;
        }
    }

    // ----- 소환: 적을 거듭 꿰뚫고 지나가는 칼날 날개 -----
    public class EmberSawSummon : EmberSawWeapon
    {
        protected override int NextForm => ModContent.ItemType<EmberSaw>();
        protected override int TopPrefix => SerpentForm.PrefixGodly;

        public override void SetStaticDefaults()
        {
            base.SetStaticDefaults();
            ItemID.Sets.StaffMinionSlotsRequired[Type] = 1f;
            ItemID.Sets.GamepadWholeScreenUseRange[Type] = true;
        }

        protected override void SetForm()
        {
            Item.damage = 220;
            Item.DamageType = DamageClass.Summon;
            Item.mana = 10;
            Item.useTime = Item.useAnimation = 30;
            Item.useStyle = ItemUseStyleID.HoldUp;
            Item.UseSound = SoundID.Item44;
            Item.shoot = ModContent.ProjectileType<EmberMinion>();
            Item.buffType = ModContent.BuffType<EmberMinionBuff>();
        }

        public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
        {
            player.AddBuff(Item.buffType, 2);
            Projectile proj = Projectile.NewProjectileDirect(source, Main.MouseWorld, Vector2.Zero, type, damage, knockback, player.whoAmI);
            proj.originalDamage = Item.damage;
            return false;
        }
    }

    // ================= 투사체 =================

    // 휘두르는 대검. ai[0] 겨눈 각도, ai[1] 휘두르는 쪽(-1/1), ai[2] 걸리는 시간
    public class EmberSlash : EmberShot
    {
        const float Half = 2.0f, Grip = 18f, Length = 196f, Width = 46f, Size = 1.2f;

        public override void SetStaticDefaults() => Main.projFrames[Type] = 2;
        public override void SetDefaults() => Friendly(20, 120, DamageClass.Melee, -1);
        public override bool ShouldUpdatePosition() => false;

        // 천천히 들었다가 빠르게 베고 끝에서 멈춤
        float AngleAt(float age)
        {
            float t = MathHelper.Clamp(age / Projectile.ai[2], 0f, 1f);
            return Projectile.ai[0] + Projectile.ai[1] * Half * (2f * MathHelper.SmoothStep(0f, 1f, MathHelper.SmoothStep(0f, 1f, t)) - 1f);
        }

        public override void AI()
        {
            Player owner = Owner;
            Age++;
            if (!owner.active || owner.dead || Age > Projectile.ai[2])
            {
                Projectile.Kill();
                return;
            }
            Projectile.Center = owner.MountedCenter;
            Projectile.rotation = AngleAt(Age);
            owner.heldProj = Projectile.whoAmI;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, Projectile.rotation - MathHelper.PiOver2);

            // 가운데를 지날 때 검기를 날림
            if (Age == (int)(Projectile.ai[2] / 2f) && Projectile.owner == Main.myPlayer)
                Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center + Projectile.ai[0].ToRotationVector2() * 60f, Projectile.ai[0].ToRotationVector2() * EmberWave.Speed,
                    ModContent.ProjectileType<EmberWave>(), Projectile.damage, Projectile.knockBack, Projectile.owner);

            if (Main.dedServ)
                return;
            Vector2 dir = Projectile.rotation.ToRotationVector2();
            for (int i = 0; i < 2; i++)
                Dust.NewDustPerfect(Projectile.Center + dir * Main.rand.NextFloat(60f, Length), DustID.Torch, dir.RotatedBy(Projectile.ai[1] * MathHelper.PiOver2) * Main.rand.NextFloat(1f, 4f), 0, default, 1.8f).noGravity = true;
            Lighting.AddLight(Projectile.Center + dir * 120f, 1f, 0.5f, 0.2f);
        }

        // 이번 틱에 검이 지나간 부채꼴을 셋으로 나누어 살핌
        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        {
            for (int i = 0; i < 3; i++)
            {
                Vector2 dir = AngleAt(Age - i / 3f).ToRotationVector2();
                if (Touches(targetHitbox, Projectile.Center + dir * Grip, Projectile.Center + dir * Length, Width))
                    return true;
            }
            return false;
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D tex = TextureAssets.Projectile[Type].Value;
            Rectangle frame = tex.Frame(1, 2, 0, (int)Age / 2 % 2);
            Vector2 pos = Projectile.Center - Main.screenPosition, origin = new Vector2(14f, 32f);
            for (int i = 4; i >= 1; i--)
                if (Age > i)
                    Main.EntitySpriteDraw(tex, pos, frame, new Color(255, 110, 40, 0) * (0.34f / i), AngleAt(Age - i * 0.8f), origin, Size, SpriteEffects.None, 0);
            Main.EntitySpriteDraw(tex, pos, frame, Color.White, Projectile.rotation, origin, Size, SpriteEffects.None, 0);
            return false;
        }
    }

    // 불의 검기: 꿰뚫고 지나가며 두 번쯤 벰
    public class EmberWave : EmberShot
    {
        public const float Speed = 18f;

        public override void SetDefaults() => Friendly(40, 46, DamageClass.Melee, 6);

        public override void AI()
        {
            Age++;
            Projectile.rotation = Projectile.velocity.ToRotation();
            if (Main.rand.NextBool(2))
            {
                Vector2 n = Projectile.rotation.ToRotationVector2().RotatedBy(MathHelper.PiOver2);
                Dust.NewDustPerfect(Projectile.Center + n * Main.rand.NextFloat(-46f, 46f), DustID.Torch, -Projectile.velocity * 0.15f, 0, default, 1.5f).noGravity = true;
            }
            Lighting.AddLight(Projectile.Center, 0.9f, 0.45f, 0.2f);
        }

        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        {
            Vector2 dir = Projectile.rotation.ToRotationVector2(), n = dir.RotatedBy(MathHelper.PiOver2);
            Vector2 mid = Projectile.Center + dir * 10f, a = Projectile.Center - dir * 16f - n * 48f, b = Projectile.Center - dir * 16f + n * 48f;
            return Touches(targetHitbox, a, mid, 22f) || Touches(targetHitbox, mid, b, 22f);
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D tex = TextureAssets.Projectile[Type].Value;
            Vector2 pos = Projectile.Center - Main.screenPosition, origin = new Vector2(40f, 60f);
            float a = Math.Min(1f, Age / 3f) * Math.Min(1f, Projectile.timeLeft / 12f);
            for (int i = 3; i >= 1; i--)
                Main.EntitySpriteDraw(tex, pos - Projectile.velocity * i * 0.9f, null, new Color(255, 100, 40, 0) * (0.32f / i * a), Projectile.rotation, origin, 1f - i * 0.05f, SpriteEffects.None, 0);
            Main.EntitySpriteDraw(tex, pos, null, Color.White * a, Projectile.rotation, origin, 1f, SpriteEffects.None, 0);
            return false;
        }
    }

    // 톱날: 적에게 닿으면 느려져 파고들며 갈아내고, 네 번 갈면 부서짐
    public class EmberDisc : EmberShot
    {
        public const float Speed = 21f;
        const int Grinds = 4;

        public override void SetDefaults()
        {
            Friendly(26, 90, DamageClass.Ranged, 6);
            Projectile.penetrate = Grinds;
        }

        public override void AI()
        {
            Age++;
            float v = Projectile.velocity.Length();
            if (v > 0.1f && v < Speed)
                Projectile.velocity *= Math.Min(1.05f, Speed / v);
            Projectile.rotation += 0.45f * (Projectile.velocity.X < 0f ? -1 : 1);
            Lighting.AddLight(Projectile.Center, 0.7f, 0.35f, 0.15f);
        }

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            base.OnHitNPC(target, hit, damageDone);
            if (Projectile.velocity.Length() > Speed * 0.3f)
            {
                Projectile.velocity *= 0.25f;
                Projectile.netUpdate = true;
            }
            for (int i = 0; i < 4; i++)
                Dust.NewDustPerfect(Projectile.Center, DustID.Torch, Main.rand.NextVector2CircularEdge(5f, 5f), 0, default, 1.4f).noGravity = true;
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D tex = TextureAssets.Projectile[Type].Value;
            Vector2 pos = Projectile.Center - Main.screenPosition;
            float a = Math.Min(1f, Projectile.timeLeft / 10f);
            for (int i = 2; i >= 1; i--)
                Main.EntitySpriteDraw(tex, pos - Projectile.velocity * i * 0.8f, null, new Color(255, 110, 40, 0) * (0.4f / i * a), Projectile.rotation - i * 0.4f, tex.Size() / 2f, 1f, SpriteEffects.None, 0);
            Main.EntitySpriteDraw(tex, pos, null, Color.White * a, Projectile.rotation, tex.Size() / 2f, 1f, SpriteEffects.None, 0);
            return false;
        }
    }

    // 불기둥: 커서 아래에서 위로 솟구침
    public class EmberPillar : EmberShot
    {
        const int Rise = 6, Burn = 32, Fade = 8;
        const float Below = 210f, Tall = 470f, Width = 84f;
        public override string Texture => SeaBoss.Dir + "AltFlame";

        public override void SetStaticDefaults() => Main.projFrames[Type] = 4;
        public override void SetDefaults() => Friendly(20, Rise + Burn + Fade, DamageClass.Magic, 9);
        public override bool ShouldUpdatePosition() => false;

        float Height => MathHelper.Clamp(Age / Rise, 0f, 1f) * Tall;
        Vector2 Foot => Projectile.Center + new Vector2(0f, Below);

        public override void AI()
        {
            Age++;
            for (int i = 0; i < 4; i++)
                Lighting.AddLight(Foot - new Vector2(0f, Height * i / 3f), 1f, 0.5f, 0.2f);
            if (Main.rand.NextBool(2))
                Dust.NewDustPerfect(Foot + new Vector2(Main.rand.NextFloat(-Width, Width) * 0.5f, -Main.rand.NextFloat(Height)), DustID.Torch, new Vector2(0f, -6f), 0, default, 1.9f).noGravity = true;
        }

        public override bool? CanHitNPC(NPC target) => Age <= Rise + Burn ? null : false;

        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) => Touches(targetHitbox, Foot, Foot - new Vector2(0f, Height), Width * 0.8f);

        public override bool PreDraw(ref Color lightColor)
        {
            const float Up = -MathHelper.PiOver2;
            Vector2 foot = Foot - Main.screenPosition;
            float fade = Math.Min(1f, Projectile.timeLeft / (float)Fade), h = Height;
            Line(foot, Up, h, Width * 1.15f * fade, new Color(190, 30, 10, 0) * (0.45f * fade));
            Line(foot, Up, h, Width * 0.74f * fade, new Color(255, 110, 30, 0) * (0.65f * fade));
            Line(foot, Up, h, Width * 0.34f * fade, new Color(255, 225, 130, 0) * (0.9f * fade));
            Texture2D tex = TextureAssets.Projectile[Type].Value;
            for (int i = 0; i < 14; i++)     // 기둥을 타고 오르는 불꽃
            {
                float d = (i * 47f + Age * 22f) % Tall;
                if (d > h) continue;
                float x = (float)Math.Sin(i * 2.4f + Age * 0.2f) * Width * 0.34f;
                Main.EntitySpriteDraw(tex, foot + new Vector2(x, -d), tex.Frame(1, 4, 0, (i + (int)Age / 4) % 4), new Color(255, 170, 90, 0) * (0.6f * fade), Up, new Vector2(42f, 18f), 1f, SpriteEffects.None, 0);
            }
            for (int i = -2; i <= 2; i++)     // 네모난 위쪽 끝에서 불꽃 다섯 갈래가 위로 치솟음
            {
                Vector2 at = foot + new Vector2(i * Width * 0.21f * fade, Math.Abs(i) * 7f + 6f - h);
                Rectangle part = tex.Frame(1, 4, 0, (i + 2 + (int)Age / 4) % 4);
                float size = 1.7f - 0.2f * Math.Abs(i);
                Main.EntitySpriteDraw(tex, at, part, new Color(255, 150, 60, 0) * (0.9f * fade), MathHelper.PiOver2, new Vector2(42f, 18f), size, SpriteEffects.None, 0);
            }
            return false;
        }
    }

    public class EmberMinionBuff : SeaMinionBuff
    {
        protected override int Minion => ModContent.ProjectileType<EmberMinion>();
    }

    // 소환수: 칼날 날개. 적을 꿰뚫고 지나간 뒤 돌아서서 다시 꿰뚫음. ai[0] 이번 돌진의 남은 시간
    public class EmberMinion : SeaMinion
    {
        const int DashTicks = 15;
        const float DashSpeed = 34f;
        protected override int Buff => ModContent.BuffType<EmberMinionBuff>();

        public override void SetDefaults() => Minion(40, 12);
        public override bool MinionContactDamage() => true;
        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone) => target.AddBuff(BuffID.OnFire3, 180);

        protected override void Fight(NPC target, float angle)
        {
            Vector2 to = target.Center + target.velocity * 4f - Projectile.Center;
            if (to.Length() > 420f)                 // 멀면 우선 따라붙음
            {
                Projectile.ai[0] = 0f;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, to.SafeNormalize(Vector2.UnitY) * 44f, 0.2f);
            }
            else if (--Projectile.ai[0] <= 0f)      // 돌진이 끝나면 곧바로 다음 돌진. 무리마다 방향이 조금씩 다름
            {
                Projectile.ai[0] = DashTicks;
                Projectile.velocity = (to + angle.ToRotationVector2() * 24f).SafeNormalize(Vector2.UnitY) * DashSpeed + target.velocity * 0.5f;
            }
            Projectile.rotation = Projectile.velocity.ToRotation();
            Lighting.AddLight(Projectile.Center, 0.6f, 0.3f, 0.12f);
        }

        protected override void Idle()
        {
            Projectile.ai[0] = 0f;
            Projectile.rotation = Projectile.rotation.AngleLerp(Owner.direction > 0 ? -0.35f : MathHelper.Pi + 0.35f, 0.15f);
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D tex = TextureAssets.Projectile[Type].Value;
            Rectangle frame = tex.Frame(1, 4, 0, Projectile.frame);
            Vector2 pos = Projectile.Center - Main.screenPosition, origin = frame.Size() / 2f;
            SpriteEffects flip = Math.Cos(Projectile.rotation) < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;   // 왼쪽을 볼 때 뒤집히지 않게 함
            if (Projectile.velocity.Length() > 20f)
                for (int i = 3; i >= 1; i--)
                    Main.EntitySpriteDraw(tex, pos - Projectile.velocity * i * 0.6f, frame, new Color(255, 100, 40, 0) * (0.36f / i), Projectile.rotation, origin, 1f, flip, 0);
            Main.EntitySpriteDraw(tex, pos, frame, Color.White, Projectile.rotation, origin, 1f, flip, 0);
            return false;
        }
    }
}
