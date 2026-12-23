using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using fisola.Items;

namespace fisola.Content.Projectiles
{
    public class big_slash : ModProjectile
    {
        // 이미지 파일 위치: 모드이름/폴더/파일이름 (확장자 .png 제외)
        public override string Texture => "fisola/Content/Projectiles/big_slash";

        // 초승달 모양의 볼록한 쪽이 앞으로 가도록 90도 돌림
        // 방향이 반대로 보이면 90 → -90 으로, 옆으로 눕는 느낌이면 0 으로 바꿔보세요
        const float SpriteAngleOffsetDegrees = 0f;

        public override void SetDefaults()
        {
            Projectile.width = 192;
            Projectile.height = 192;
            Projectile.friendly = true;
            Projectile.hostile = false;
            Projectile.DamageType = DamageClass.Melee;
            Projectile.penetrate = -1;      // 적을 계속 관통
            Projectile.timeLeft = 40;       // 약 0.7초 뒤 사라짐
            Projectile.tileCollide = false; // 벽을 통과
            Projectile.ignoreWater = true;

            // 같은 적을 연속으로 때리는 간격 제한
            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = 15;
        }

        public override void AI()
        {
            // 날아가는 방향으로 이미지 회전
            Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.ToRadians(SpriteAngleOffsetDegrees);

            // 점점 느려짐
            Projectile.velocity *= 0.98f;

            // 마지막 12프레임 동안 서서히 투명해짐
            if (Projectile.timeLeft < 12)
                Projectile.alpha += 21;
        }

        // 어두운 곳에서도 밝게 보이게
        public override Color? GetAlpha(Color lightColor)
        {
            return Color.White * Projectile.Opacity;
        }

    }
}
