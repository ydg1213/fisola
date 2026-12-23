using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using fisola.Items;

namespace fisola.Content.Projectiles
{
    public class small_slash : ModProjectile
    {
        // 이미지 파일 위치: 모드이름/폴더/파일이름 (확장자 .png 제외)
        public override string Texture => "fisola/Content/Projectiles/small_slash";

        // 이미지가 날아가는 방향과 안 맞아 보이면 이 각도(도)를 바꾸세요
        const float SpriteAngleOffsetDegrees = 0f;

        public override void SetDefaults()
        {
            Projectile.width = 80;
            Projectile.height = 80;
            Projectile.friendly = true;
            Projectile.hostile = false;
            Projectile.DamageType = DamageClass.Melee;
            Projectile.penetrate = 2;       // 적 2마리까지 관통
            Projectile.timeLeft = 30;       // 약 0.5초 뒤 사라짐
            Projectile.tileCollide = false; // 벽을 통과
            Projectile.ignoreWater = true;

            // 같은 적을 연속으로 때리는 간격 제한
            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = 10;
        }

        public override void AI()
        {
            // 날아가는 방향으로 이미지 회전
            Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.ToRadians(SpriteAngleOffsetDegrees);

            // 점점 느려짐
            Projectile.velocity *= 0.97f;

            // 마지막 10프레임 동안 서서히 투명해짐
            if (Projectile.timeLeft < 10)
                Projectile.alpha += 25;
        }

        // 어두운 곳에서도 밝게 보이게
        public override Color? GetAlpha(Color lightColor)
        {
            return Color.White * Projectile.Opacity;
        }

     }
}
