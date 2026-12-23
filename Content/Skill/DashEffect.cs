using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace fisola.Content.Skill
{
    // 대미지 없는 이펙트 전용 발사체. ai0 = 종류(0 = 큰 파동, 1~9 = 작은 파동, 10 = 거품/반짝이), ai1 = 회전각
    public class DashEffect : ModProjectile
    {
        public override string Texture => "fisola/Content/Skill/Dash/dash_10_heavy_wave";

        // ===== 조정하기 쉬운 숫자들 =====
        const float BigLength = 420f;     // 큰 파동의 화면상 길이 (픽셀)
        const float SmallScale = 0.45f;   // 작은 파동 배율 (원본 크기 기준)
        const float ParticleScale = 0.6f; // 거품/반짝이 배율
        const int BurstTicks = 30;        // 작은 효과가 유지되는 시간 (30 = 0.5초, 1초보다 짧게)
        const int ParticleTicks = 40;     // 거품/반짝이 유지 시간
        const int BigFadeTicks = 8;       // 큰 파동이 돌진 후 사라지는 시간

        static readonly string[] Paths =
        {
            "fisola/Content/Skill/Dash/dash_10_heavy_wave",
            "fisola/Content/Skill/Dash/dash_01_small",
            "fisola/Content/Skill/Dash/dash_02_small",
            "fisola/Content/Skill/Dash/dash_03_medium",
            "fisola/Content/Skill/Dash/dash_04_medium",
            "fisola/Content/Skill/Dash/dash_05_large",
            "fisola/Content/Skill/Dash/dash_06_medium",
            "fisola/Content/Skill/Dash/dash_07_large",
            "fisola/Content/Skill/Dash/dash_08_large",
            "fisola/Content/Skill/Dash/dash_09_medium",
            "fisola/Content/Skill/Dash/particles_bubbles_sparkles",
        };

        static Asset<Texture2D>[] textures;

        static Texture2D GetTexture(int kind)
        {
            textures ??= new Asset<Texture2D>[Paths.Length];
            textures[kind] ??= ModContent.Request<Texture2D>(Paths[kind], AssetRequestMode.ImmediateLoad);
            return textures[kind].Value;
        }

        public override void Unload()
        {
            textures = null;
        }

        public override void SetStaticDefaults()
        {
            ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1000; // 큰 이미지가 화면 끝에서 갑자기 사라지지 않게
        }

        public override void SetDefaults()
        {
            Projectile.width = 16;
            Projectile.height = 16;
            Projectile.aiStyle = -1;
            Projectile.friendly = false;
            Projectile.hostile = false;
            Projectile.penetrate = -1;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.timeLeft = 60;
        }

        static int Lifetime(int kind)
        {
            if (kind == 0) return DashPlayer.DashTicks + BigFadeTicks;
            if (kind == 10) return ParticleTicks;
            return BurstTicks;
        }

        public override void AI()
        {
            int kind = (int)Projectile.ai[0];

            // 첫 프레임: 수명 설정
            if (Projectile.localAI[0] == 0f)
            {
                Projectile.localAI[0] = 1f;
                Projectile.timeLeft = Lifetime(kind);
                Projectile.localAI[1] = Projectile.timeLeft;
            }

            if (kind == 0)
            {
                // 큰 파동은 돌진하는 캐릭터를 따라다님
                Player owner = Main.player[Projectile.owner];
                if (owner.active)
                    Projectile.Center = owner.Center;
                Lighting.AddLight(Projectile.Center, 0.2f, 0.5f, 0.9f);
            }

            Projectile.rotation = Projectile.ai[1];
        }

        public override bool PreDraw(ref Color lightColor)
        {
            int kind = (int)Projectile.ai[0];
            if (kind < 0 || kind >= Paths.Length || Projectile.localAI[1] <= 0f)
                return false;

            Texture2D tex = GetTexture(kind);
            float total = Projectile.localAI[1];
            float life = Projectile.timeLeft;
            float elapsed = total - life;

            // 나타나기: 처음 3틱 동안 / 사라지기: 마지막 fadeOut틱 동안
            float fadeOutTicks = kind == 0 ? BigFadeTicks : Math.Min(total * 0.5f, 15f);
            float alpha = MathHelper.Clamp(elapsed / 3f, 0f, 1f) * MathHelper.Clamp(life / fadeOutTicks, 0f, 1f);

            float scale;
            Vector2 origin;
            float rotation = Projectile.rotation;
            SpriteEffects fx = SpriteEffects.None;

            if (kind == 0)
            {
                scale = BigLength / tex.Width;
                origin = new Vector2(tex.Width * 0.97f, tex.Height / 2f); // 오른쪽 끝(뾰족한 앞부분)이 캐릭터 위치
            }
            else if (kind == 10)
            {
                // 거품/반짝이: 회전 없이 천천히 커지며 떠오름
                scale = ParticleScale * (0.8f + 0.2f * MathHelper.Clamp(elapsed / 10f, 0f, 1f));
                origin = new Vector2(tex.Width / 2f, tex.Height / 2f);
                rotation = 0f;
            }
            else
            {
                // 작은 파동: 처음 6틱 동안 커지면서 튀어나옴
                float pop = MathHelper.Clamp(elapsed / 6f, 0f, 1f);
                scale = SmallScale * (0.7f + 0.3f * pop);
                origin = new Vector2(tex.Width / 2f, tex.Height / 2f);
            }

            // 왼쪽으로 돌진할 때 그림이 뒤집어지지 않게
            if (kind != 10 && Math.Cos(rotation) < 0)
                fx = SpriteEffects.FlipVertically;

            Main.EntitySpriteDraw(tex, Projectile.Center - Main.screenPosition, null,
                Color.White * alpha, rotation, origin, scale, fx, 0);

            return false; // 기본 그리기는 하지 않음
        }
    }
}