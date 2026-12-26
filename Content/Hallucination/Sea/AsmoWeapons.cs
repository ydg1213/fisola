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
    //  [심해의 자장가] 아스모데이우스의 무기
    //   네 형태 모두 '느리게 다가가 놓아주지 않는다'는 움직임을 씁니다.
    // ================================================================
    public abstract class LullabyWeapon : ShiftWeapon
    {
        protected override string FlavorKey => "tip.Lullaby.flavor";
        protected override Color FlavorColor => new Color(200, 170, 255);
    }

    // ----- 근접: 촉수 두 가닥이 양옆으로 휘어 나가 커서에서 만남 -----
    public class Lullaby : LullabyWeapon
    {
        public const float MinReach = 140f, MaxReach = 560f;
        protected override int NextForm => ModContent.ItemType<LullabyRanged>();
        protected override int TopPrefix => SerpentForm.PrefixLegendary;

        public override void SetStaticDefaults()
        {
            base.SetStaticDefaults();
            Item.staff[Type] = true;   // 비스듬히 그린 그림을 커서 쪽으로 겨눔
        }

        protected override void SetForm()
        {
            Item.damage = 430;
            Item.DamageType = DamageClass.Melee;
            Item.useTime = Item.useAnimation = 24;
            Item.useStyle = ItemUseStyleID.Shoot;
            Item.UseSound = SoundID.Item153 with { Pitch = -0.2f, Volume = 0.7f };
            Item.shoot = ModContent.ProjectileType<LullabyArm>();
            Item.shootSpeed = 1f;
        }

        public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
        {
            Vector2 aim = Main.MouseWorld - player.MountedCenter;
            aim = aim.SafeNormalize(Vector2.UnitX * player.direction) * MathHelper.Clamp(aim.Length(), MinReach, MaxReach);
            for (int side = -1; side <= 1; side += 2)
                Projectile.NewProjectile(source, player.MountedCenter, Vector2.Zero, type, damage, knockback, player.whoAmI, side, aim.X, aim.Y);
            return false;
        }
    }

    // ----- 원거리: 느려졌다가 가장 가까운 적에게 스며드는 눈물 세 방울 -----
    public class LullabyRanged : LullabyWeapon
    {
        const float Spread = 0.16f;
        protected override int NextForm => ModContent.ItemType<LullabyMagic>();
        protected override int TopPrefix => SerpentForm.PrefixUnreal;

        protected override void SetForm()
        {
            Item.damage = 235;
            Item.DamageType = DamageClass.Ranged;
            Item.useTime = Item.useAnimation = 10;
            Item.useStyle = ItemUseStyleID.Shoot;
            Item.UseSound = SoundID.Item85 with { Pitch = -0.1f, Volume = 0.8f };
            Item.shoot = ModContent.ProjectileType<LullabyTear>();
            Item.shootSpeed = 19f;
        }

        public override Vector2? HoldoutOffset() => new Vector2(-10f, 2f);

        public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
        {
            for (int i = -1; i <= 1; i++)
                Projectile.NewProjectile(source, position, velocity.RotatedBy(i * Spread), type, damage, knockback, player.whoAmI);
            return false;
        }
    }

    // ----- 마법: 커서 자리에 종을 띄움. 울릴 때마다 둘레의 적이 모두 다침 -----
    public class LullabyMagic : LullabyWeapon
    {
        protected override int NextForm => ModContent.ItemType<LullabySummon>();
        protected override int TopPrefix => SerpentForm.PrefixMythical;

        protected override void SetForm()
        {
            Item.damage = 495;
            Item.DamageType = DamageClass.Magic;
            Item.mana = 18;
            Item.useTime = Item.useAnimation = 28;
            Item.useStyle = ItemUseStyleID.HoldUp;
            Item.UseSound = SoundID.Item35 with { Pitch = -0.5f };
            Item.shoot = ModContent.ProjectileType<LullabyBell>();
            Item.shootSpeed = 1f;
        }

        public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
        {
            Projectile.NewProjectile(source, Main.MouseWorld, Vector2.Zero, type, damage, knockback, player.whoAmI);
            return false;
        }
    }

    // ----- 소환: 졸린 새끼 해파리가 적 곁을 떠다니며 눈물을 쏨 -----
    public class LullabySummon : LullabyWeapon
    {
        protected override int NextForm => ModContent.ItemType<Lullaby>();
        protected override int TopPrefix => SerpentForm.PrefixGodly;

        public override void SetStaticDefaults()
        {
            base.SetStaticDefaults();
            ItemID.Sets.StaffMinionSlotsRequired[Type] = 1f;
            ItemID.Sets.GamepadWholeScreenUseRange[Type] = true;
        }

        protected override void SetForm()
        {
            Item.damage = 170;
            Item.DamageType = DamageClass.Summon;
            Item.mana = 10;
            Item.useTime = Item.useAnimation = 30;
            Item.useStyle = ItemUseStyleID.HoldUp;
            Item.UseSound = SoundID.Item44;
            Item.shoot = ModContent.ProjectileType<LullabyMinion>();
            Item.buffType = ModContent.BuffType<LullabyMinionBuff>();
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

    // 촉수 한 가닥. ai[0] 휘는 쪽(-1/1), ai[1]·ai[2] 주인에게서 끝점까지
    public class LullabyArm : SeaShot
    {
        const int Out = 9, Hold = 8, Back = 9, Steps = 12;
        const float Bend = 0.42f, Width = 24f, Link = 22f;

        public override void SetStaticDefaults() => Main.projFrames[Type] = 3;
        public override void SetDefaults() => Friendly(10, 60, DamageClass.Melee, 12);
        public override bool ShouldUpdatePosition() => false;

        float Reach => Age < Out ? (float)Math.Sin(Age / Out * MathHelper.PiOver2) : Age < Out + Hold ? 1f : Math.Max(0f, 1f - (Age - Out - Hold) / Back);

        // 휘어진 길 위의 한 점 (t: 0 = 손, 1 = 끝)
        Vector2 Point(float t)
        {
            Vector2 aim = new Vector2(Projectile.ai[1], Projectile.ai[2]);
            Vector2 mid = aim * 0.5f + new Vector2(-aim.Y, aim.X) * (Bend * Projectile.ai[0] * (0.8f + 0.2f * (float)Math.Sin(Age * 0.4f)));
            return Projectile.Center + mid * (2f * t * (1f - t)) + aim * (t * t);
        }

        public override void AI()
        {
            Age++;
            Projectile.Center = Owner.MountedCenter;
            if (!Owner.active || Owner.dead || Age >= Out + Hold + Back)
            {
                Projectile.Kill();
                return;
            }
            Lighting.AddLight(Point(Reach), 0.45f, 0.25f, 0.55f);
        }

        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        {
            float reach = Reach;
            Vector2 from = Point(0f);
            for (int i = 1; i <= Steps; i++)
            {
                Vector2 to = Point(reach * i / Steps);
                if (Touches(targetHitbox, from, to, Width))
                    return true;
                from = to;
            }
            return false;
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D tex = TextureAssets.Projectile[Type].Value;
            float reach = Reach, length = 0f;
            Vector2 last = Point(0f);
            for (int i = 1; i <= 24; i++)
            {
                Vector2 p = Point(reach * i / 24f);
                length += Vector2.Distance(last, p);
                last = p;
            }
            int n = Math.Max(1, (int)(length / Link));
            for (int i = 0; i <= n; i++)
            {
                float t = reach * i / n;
                Vector2 at = Point(t), ahead = Point(Math.Min(reach, t + 0.02f)) - Point(Math.Max(0f, t - 0.02f));
                float thick = 1.1f - 0.4f * i / n;     // 손 쪽이 굵고 끝으로 갈수록 가늘어짐
                int f = i == n ? 2 : i % 3 == 1 ? 1 : 0;
                Main.EntitySpriteDraw(tex, at - Main.screenPosition, tex.Frame(1, 3, 0, f), Color.White, ahead.ToRotation(), new Vector2(f == 2 ? 10f : 12f, 12f),
                    new Vector2(1.08f, thick), Projectile.ai[0] > 0f ? SpriteEffects.None : SpriteEffects.FlipVertically, 0);
            }
            return false;
        }
    }

    // 눈물: 느려졌다가 가장 가까운 적을 따라감
    public class LullabyTear : SeaShot
    {
        const int Slow = 9;
        const float HomeRange = 620f, HomeSpeed = 24f;
        protected virtual DamageClass Kind => DamageClass.Ranged;

        public override string Texture => SeaBoss.Dir + "LullabyTear";
        public override void SetDefaults()
        {
            Friendly(18, 150, Kind, -1);
            Projectile.penetrate = 1;
        }

        public override void AI()
        {
            Age++;
            if (Age <= Slow)
                Projectile.velocity *= 0.95f;
            else
            {
                NPC target = Nearest(Projectile.Center, HomeRange);
                if (target != null)
                    Projectile.velocity = Vector2.Lerp(Projectile.velocity, (target.Center - Projectile.Center).SafeNormalize(Vector2.Zero) * HomeSpeed, 0.13f);
            }
            Projectile.rotation = Projectile.velocity.ToRotation();
            Lighting.AddLight(Projectile.Center, 0.4f, 0.2f, 0.45f);
        }

        public override void OnKill(int timeLeft)
        {
            for (int i = 0; i < 5; i++)
                Dust.NewDustPerfect(Projectile.Center, DustID.PinkTorch, Main.rand.NextVector2Circular(3f, 3f), 0, default, 1.2f).noGravity = true;
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D tex = TextureAssets.Projectile[Type].Value;
            Vector2 pos = Projectile.Center - Main.screenPosition, origin = new Vector2(27f, 10f);
            float a = Math.Min(1f, Projectile.timeLeft / 12f);
            for (int i = 2; i >= 1; i--)
                Main.EntitySpriteDraw(tex, pos - Projectile.velocity * i * 0.7f, null, new Color(200, 90, 230, 0) * (0.35f / i * a), Projectile.rotation, origin, 1f, SpriteEffects.None, 0);
            Main.EntitySpriteDraw(tex, pos, null, Color.White * a, Projectile.rotation, origin, 1f, SpriteEffects.None, 0);
            return false;
        }
    }

    // 소환수가 쏘는 눈물
    public class LullabyDrop : LullabyTear
    {
        protected override DamageClass Kind => DamageClass.Summon;
        public override void SetStaticDefaults() => ProjectileID.Sets.MinionShot[Type] = true;
    }

    // 울리는 종: 눈을 뜬 동안 네 번 울림. 울릴 때마다 둘레의 적이 한 번씩 다침
    public class LullabyBell : SeaShot
    {
        const int Wake = 8, Ring = 14, Rings = 4, Sleep = 12;
        const float Radius = 160f;

        public override void SetStaticDefaults() => Main.projFrames[Type] = 3;
        public override void SetDefaults() => Friendly(40, Wake + Ring * Rings + Sleep, DamageClass.Magic, Ring);
        public override bool ShouldUpdatePosition() => false;

        bool Ringing => Age > Wake && Age <= Wake + Ring * Rings;

        public override void AI()
        {
            Age++;
            Projectile.frame = Ringing ? 2 : Age > 4 && Age < Wake + Ring * Rings + 6 ? 1 : 0;
            if (Ringing && (Age - Wake - 1) % Ring == 0)
                SoundEngine.PlaySound(SoundID.Item35 with { Pitch = -0.7f, Volume = 0.45f, MaxInstances = 3 }, Projectile.Center);
            Lighting.AddLight(Projectile.Center, 0.7f, 0.4f, 0.8f);
        }

        public override bool? CanHitNPC(NPC target) => Ringing ? null : false;

        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        {
            Vector2 near = Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            return Vector2.Distance(near, Projectile.Center) < Radius;
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D tex = TextureAssets.Projectile[Type].Value;
            Rectangle frame = tex.Frame(1, 3, 0, Projectile.frame);
            Vector2 pos = Projectile.Center - Main.screenPosition;
            float a = Math.Min(1f, Age / 6f) * Math.Min(1f, Projectile.timeLeft / 10f);
            if (Ringing)     // 번져 나가는 물결
                for (int k = 0; k < 2; k++)
                {
                    float q = ((Age - Wake - 1) % Ring + k * Ring * 0.5f) % Ring / Ring;
                    Circle(pos, 30f + (Radius - 30f) * q, 3f, new Color(220, 130, 255, 0) * (0.75f * (1f - q) * a));
                }
            Circle(pos, Radius, 2f, new Color(180, 110, 255, 0) * (0.28f * a));
            float sway = Ringing ? 0.12f * (float)Math.Sin(Age * MathHelper.TwoPi / Ring) : 0f;
            Main.EntitySpriteDraw(tex, pos, frame, Color.White * a, sway, new Vector2(frame.Width / 2f, 26f), 1f, SpriteEffects.None, 0);
            return false;
        }

        static void Circle(Vector2 center, float radius, float thick, Color c)
        {
            const int Cuts = 40;
            float seg = MathHelper.TwoPi / Cuts, length = 2f * radius * (float)Math.Tan(seg / 2f);
            for (int i = 0; i < Cuts; i++)
            {
                float a = seg * i;
                Line(center + a.ToRotationVector2() * radius - (a + MathHelper.PiOver2).ToRotationVector2() * (length / 2f), a + MathHelper.PiOver2, length, thick, c);
            }
        }
    }

    public class LullabyMinionBuff : SeaMinionBuff
    {
        protected override int Minion => ModContent.ProjectileType<LullabyMinion>();
    }

    // 소환수: 졸린 새끼 해파리. 적의 둘레를 떠다니다가 눈을 뜨고 눈물 두 방울을 쏨. ai[0] 다음 발사까지
    public class LullabyMinion : SeaMinion
    {
        const int ShotEvery = 28;
        const float Hover = 150f, ShotSpeed = 13f;
        protected override int Buff => ModContent.BuffType<LullabyMinionBuff>();

        public override void SetDefaults() => Minion(34, 20);
        public override bool MinionContactDamage() => false;   // 몸이 아니라 눈물로만 싸움

        protected override void Fight(NPC target, float angle)
        {
            float r = Hover + Math.Min(120f, (target.width + target.height) * 0.25f);
            Vector2 dest = target.Center + angle.ToRotationVector2() * r;
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, Limit((dest - Projectile.Center) * 0.22f, 40f), 0.25f);
            Projectile.rotation = MathHelper.Clamp(Projectile.velocity.X * 0.02f, -0.4f, 0.4f);

            if (++Projectile.ai[0] < ShotEvery || Vector2.Distance(Projectile.Center, target.Center) > r + 260f)
                return;
            Projectile.ai[0] = 0f;
            if (Projectile.owner != Main.myPlayer)
                return;
            Vector2 v = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitY) * ShotSpeed;
            for (int side = -1; side <= 1; side += 2)
                Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, v.RotatedBy(side * 0.5f), ModContent.ProjectileType<LullabyDrop>(),
                    Projectile.damage, Projectile.knockBack, Projectile.owner);
        }

        protected override void Idle() => Projectile.rotation = MathHelper.Clamp(Projectile.velocity.X * 0.02f, -0.4f, 0.4f);

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D tex = TextureAssets.Projectile[Type].Value;
            bool awake = Projectile.ai[0] > ShotEvery - 10;           // 쏘기 직전에만 눈을 뜸
            Rectangle frame = tex.Frame(1, 4, 0, awake ? 3 : Projectile.frame % 3);
            Main.EntitySpriteDraw(tex, Projectile.Center - Main.screenPosition, frame, Color.White, Projectile.rotation, frame.Size() / 2f, 1f, SpriteEffects.None, 0);
            return false;
        }
    }
}
