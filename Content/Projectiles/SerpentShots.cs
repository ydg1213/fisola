using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using fisola.Content.Skill;

namespace fisola.Content.Projectiles
{
    // 원거리(총) / 마법(지팡이) 형태가 쏘는 투사체. 움직임은 small_slash / big_slash와 같습니다.
    public abstract class SerpentShot : ModProjectile
    {
        protected abstract bool IsBig { get; }
        protected abstract DamageClass ShotClass { get; }

        // 그림에서 머리(날아가는 쪽 끝)가 있는 위치 (가로 0~1). 꼬리가 왼쪽, 머리가 오른쪽인 그림 기준
        const float HeadFracX = 0.72f;

        public override void SetDefaults()
        {
            int size = IsBig ? 96 : 56;
            Projectile.width = size;
            Projectile.height = size;
            Projectile.friendly = true;
            Projectile.hostile = false;
            Projectile.DamageType = ShotClass;
            Projectile.penetrate = IsBig ? -1 : 2;
            Projectile.timeLeft = IsBig ? 40 : 30;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = IsBig ? 15 : 10;
        }

        public override void AI()
        {
            Projectile.rotation = Projectile.velocity.ToRotation();
            Projectile.velocity *= IsBig ? 0.98f : 0.97f;

            int fadeStart = IsBig ? 12 : 10;
            if (Projectile.timeLeft < fadeStart)
                Projectile.alpha += IsBig ? 21 : 25;

            if (Main.rand.NextBool(IsBig ? 3 : 6))
            {
                Dust d = Dust.NewDustDirect(Projectile.Center - Projectile.velocity.SafeNormalize(Vector2.UnitX) * 20f,
                    8, 8, Terraria.ID.DustID.BlueTorch, 0f, 0f, 120, default, IsBig ? 1.2f : 0.9f);
                d.noGravity = true;
                d.velocity *= 0.3f;
            }
        }

        // 프로비던스 패시브: 표식 없이 확률로 피해 증가
        public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
        {
            if (Projectile.owner == Main.myPlayer)
                SerpentForm.ApplyProvidence(Main.player[Projectile.owner], ref modifiers);
        }

        public override Color? GetAlpha(Color lightColor) => Color.White * Projectile.Opacity;

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D tex = TextureAssets.Projectile[Type].Value;
            Vector2 origin = new Vector2(tex.Width * HeadFracX, tex.Height / 2f);
            Color color = Color.White * Projectile.Opacity;
            // 왼쪽으로 날아갈 때 그림이 뒤집히지 않도록 세로로 뒤집음
            SpriteEffects fx = System.Math.Abs(Projectile.rotation) > MathHelper.PiOver2 ? SpriteEffects.FlipVertically : SpriteEffects.None;
            Main.EntitySpriteDraw(tex, Projectile.Center - Main.screenPosition, null, color, Projectile.rotation, origin, Projectile.scale, fx, 0);
            return false;
        }
    }

    public class gun_bullet_small : SerpentShot
    {
        public override string Texture => "fisola/Content/Projectiles/gun_bullet_small";
        protected override bool IsBig => false;
        protected override DamageClass ShotClass => DamageClass.Ranged;
    }

    public class gun_bullet_big : SerpentShot
    {
        public override string Texture => "fisola/Content/Projectiles/gun_bullet_big";
        protected override bool IsBig => true;
        protected override DamageClass ShotClass => DamageClass.Ranged;
    }

    public class magic_orb_small : SerpentShot
    {
        public override string Texture => "fisola/Content/Projectiles/magic_orb_small";
        protected override bool IsBig => false;
        protected override DamageClass ShotClass => DamageClass.Magic;
    }

    public class magic_orb_big : SerpentShot
    {
        public override string Texture => "fisola/Content/Projectiles/magic_orb_big";
        protected override bool IsBig => true;
        protected override DamageClass ShotClass => DamageClass.Magic;
    }
}
