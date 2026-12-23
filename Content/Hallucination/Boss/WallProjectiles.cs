using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace fisola.Content.Hallucination.Boss
{
    // 시대의 벽이 쓰는 투사체들
    public abstract class WallShot : ModProjectile
    {
        protected const string Dir = "fisola/Content/Hallucination/Boss/";
        protected abstract string Image { get; }
        protected virtual float RotationOffset => 0f;
        public override string Texture => Dir + Image;

        public override void SetDefaults()
        {
            Projectile.hostile = true;
            Projectile.friendly = false;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.penetrate = -1;
            Projectile.timeLeft = 360;
        }

        public override void AI()
        {
            Projectile.rotation = Projectile.velocity.ToRotation() + RotationOffset;
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D tex = TextureAssets.Projectile[Type].Value;
            Vector2 pos = Projectile.Center - Main.screenPosition;
            Main.EntitySpriteDraw(tex, pos, null, Color.White * Projectile.Opacity, Projectile.rotation, tex.Size() / 2f, Projectile.scale, SpriteEffects.None, 0);
            return false;
        }
    }

    // 1페이즈: 깃털 (끝이 위를 향한 그림)
    public class WallFeather : WallShot
    {
        protected override string Image => "WallFeather";
        protected override float RotationOffset => MathHelper.PiOver2;

        public override void SetDefaults()
        {
            base.SetDefaults();
            Projectile.width = 14;
            Projectile.height = 14;
        }

        public override void AI()
        {
            base.AI();
            if (Projectile.velocity.Length() < 16f)
                Projectile.velocity *= 1.015f;
            Lighting.AddLight(Projectile.Center, 0.35f, 0.4f, 0.3f);
        }
    }

    // 2페이즈: 불덩이 (머리가 오른쪽)
    public class WallFireball : WallShot
    {
        protected override string Image => "WallFireball";

        public override void SetDefaults()
        {
            base.SetDefaults();
            Projectile.width = 30;
            Projectile.height = 30;
        }

        public override void AI()
        {
            base.AI();
            Lighting.AddLight(Projectile.Center, 0.9f, 0.55f, 0.2f);
            if (Main.rand.NextBool(3))
            {
                Dust d = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, DustID.Torch, 0, 0, 0, default, 1.4f);
                d.noGravity = true;
            }
        }

        public override void OnHitPlayer(Player target, Player.HurtInfo info) => target.AddBuff(BuffID.OnFire3, 180);

        public override bool PreDraw(ref Color lightColor)
        {
            // 그림의 머리(오른쪽 끝)가 실제 위치에 오도록 원점을 머리 쪽에 둠
            Texture2D tex = TextureAssets.Projectile[Type].Value;
            Vector2 origin = new Vector2(tex.Width - tex.Height / 2f, tex.Height / 2f);
            Main.EntitySpriteDraw(tex, Projectile.Center - Main.screenPosition, null, Color.White, Projectile.rotation, origin, 1f, SpriteEffects.None, 0);
            return false;
        }
    }

    // 2페이즈: 총알
    public class WallBullet : WallShot
    {
        protected override string Image => "WallBullet";

        public override void SetDefaults()
        {
            base.SetDefaults();
            Projectile.width = 10;
            Projectile.height = 10;
            Projectile.extraUpdates = 1;
            Projectile.timeLeft = 240;
        }
    }

    // 2페이즈: 칼 휘두르기 (보스에 붙어서 부채꼴로 휩쓸기)
    //  ai[0] 보스 번호, ai[1] 시작 각도, ai[2] 방향(+1/-1)
    public class WallSwordSwing : WallShot
    {
        protected override string Image => "WallSword";
        const int Duration = 36;
        const float Sweep = 3.4f;        // 휩쓰는 각도 (라디안)
        const float Reach = 250f;        // 칼끝까지 거리
        const float Scale = 1.3f;

        public override void SetDefaults()
        {
            base.SetDefaults();
            Projectile.width = 20;
            Projectile.height = 20;
            Projectile.timeLeft = Duration;
        }

        float Angle => Projectile.ai[1] + Projectile.ai[2] * Sweep * (1f - Projectile.timeLeft / (float)Duration);

        public override void AI()
        {
            NPC boss = Main.npc[(int)Projectile.ai[0]];
            if (!boss.active || boss.type != ModContent.NPCType<WallOfEra>())
            {
                Projectile.Kill();
                return;
            }
            Projectile.Center = boss.Center;
            Projectile.rotation = Angle;
            Lighting.AddLight(Projectile.Center + Angle.ToRotationVector2() * 150f, 0.3f, 0.6f, 0.7f);
        }

        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        {
            float _ = 0f;
            Vector2 a = Projectile.Center + Angle.ToRotationVector2() * 40f;
            Vector2 b = Projectile.Center + Angle.ToRotationVector2() * Reach;
            return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), a, b, 34f, ref _);
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D tex = TextureAssets.Projectile[Type].Value;
            Vector2 pos = Projectile.Center - Main.screenPosition;
            // 칼 그림은 칼끝이 아래(+Y) → 회전에서 90도 빼서 맞춤. 손잡이를 원점으로.
            for (int i = 3; i >= 1; i--)
            {
                float back = Angle - Projectile.ai[2] * 0.12f * i;
                Main.EntitySpriteDraw(tex, pos, null, new Color(120, 220, 255, 0) * (0.25f / i), back - MathHelper.PiOver2, new Vector2(26, 40), Scale, SpriteEffects.None, 0);
            }
            Main.EntitySpriteDraw(tex, pos, null, Color.White, Angle - MathHelper.PiOver2, new Vector2(26, 40), Scale, SpriteEffects.None, 0);
            return false;
        }
    }

    // 레이저 (경고선 → 발사). 보스 몸에 붙어 따라다니고 각도는 고정.
    //  ai[0] 각도, ai[1] 종류, ai[2] 보스 번호
    public class WallBeam : ModProjectile
    {
        public const int Laser = 0, Neural = 1, NeuralFast = 2, DashWarn = 3;   // DashWarn: 돌진 방향만 알려 주는 경고선 (피해 없음)
        const string Dir = "fisola/Content/Hallucination/Boss/";
        const float Length = 2400f;
        public override string Texture => Dir + "WallLaser";

        static Asset<Texture2D> neural, warning;

        int Kind => (int)Projectile.ai[1];
        // 경고선 시간 / 발사 시간 / 판정 두께
        int Warn => Kind == Laser ? 55 : Kind == Neural ? 60 : Kind == DashWarn ? 45 : 40;
        int Fire => Kind == DashWarn ? 0 : Kind == Laser ? 30 : 35;
        float Width => Kind == Laser ? 26f : 44f;
        ref float Time => ref Projectile.localAI[0];
        bool Firing => Time >= Warn;

        public override void Load()
        {
            if (Main.dedServ) return;
            neural = ModContent.Request<Texture2D>(Dir + "WallNeuralLaser");
            warning = ModContent.Request<Texture2D>(Dir + "WallWarning");
        }

        public override void Unload() { neural = warning = null; }

        public override void SetDefaults()
        {
            Projectile.width = 10;
            Projectile.height = 10;
            Projectile.hostile = true;
            Projectile.friendly = false;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.penetrate = -1;
            Projectile.timeLeft = 200;
            Projectile.hide = false;
        }

        public override void AI()
        {
            NPC boss = Main.npc[(int)Projectile.ai[2]];
            if (boss.active && boss.type == ModContent.NPCType<WallOfEra>())
                Projectile.Center = boss.Center;
            Projectile.velocity = Vector2.Zero;

            if (Time == 0)
                Terraria.Audio.SoundEngine.PlaySound(SoundID.Item15 with { Volume = 0.6f }, Projectile.Center);
            Time++;
            if (Time == Warn && Kind != DashWarn)
                Terraria.Audio.SoundEngine.PlaySound((Kind == Laser ? SoundID.Item33 : SoundID.Item122) with { Volume = 0.9f }, Projectile.Center);
            if (Time >= Warn + Fire)
                Projectile.Kill();

            if (Firing)
            {
                Vector2 dir = Projectile.ai[0].ToRotationVector2();
                for (float d = 0; d < Length; d += 200f)
                    Lighting.AddLight(Projectile.Center + dir * d, Kind == Laser ? new Vector3(0.2f, 0.6f, 0.7f) : new Vector3(0.7f, 0.6f, 0.3f));
            }
        }

        public override bool CanHitPlayer(Player target) => Firing && Kind != DashWarn;

        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        {
            if (!Firing) return false;
            float _ = 0f;
            Vector2 dir = Projectile.ai[0].ToRotationVector2();
            return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), Projectile.Center + dir * 60f, Projectile.Center + dir * Length, Width, ref _);
        }

        public override bool ShouldUpdatePosition() => false;

        public override bool PreDraw(ref Color lightColor)
        {
            Vector2 start = Projectile.Center - Main.screenPosition;
            float rot = Projectile.ai[0];

            if (!Firing)
            {
                // 얇은 경고선: 깜빡이며 점점 진해짐
                if (warning == null || !warning.IsLoaded) return false;
                Texture2D w = warning.Value;
                float k = Time / Warn;
                float blink = 0.55f + 0.45f * (float)Math.Sin(Time * 0.6f);
                float thick = 2f + 3f * k;
                Color tint = Kind == DashWarn ? new Color(255, 90, 80) : Color.White;   // 돌진 경고선은 붉게
                Main.EntitySpriteDraw(w, start, null, tint * (0.35f + 0.5f * k) * blink, rot, new Vector2(0, w.Height / 2f), new Vector2(Length / w.Width, thick / w.Height), SpriteEffects.None, 0);
                return false;
            }

            // 발사: 첫 조각은 그림 그대로(머리 부분 포함), 나머지는 몸통 부분을 이어 붙임
            Texture2D tex = Kind == Laser ? TextureAssets.Projectile[Type].Value : neural.Value;
            float fade = Math.Min(1f, (Warn + Fire - Time) / 8f) * Math.Min(1f, (Time - Warn + 1) / 4f);
            float wobble = 1f + 0.08f * (float)Math.Sin(Time * 1.3f);
            Vector2 dir = rot.ToRotationVector2();
            Vector2 origin = new Vector2(0, tex.Height / 2f);
            int bodyFrom = tex.Width / 4;
            Main.EntitySpriteDraw(tex, start, null, Color.White * fade, rot, origin, new Vector2(1f, wobble), SpriteEffects.None, 0);
            float drawn = tex.Width;
            Rectangle src = new Rectangle(bodyFrom, 0, tex.Width - bodyFrom, tex.Height);
            while (drawn < Length)
            {
                Main.EntitySpriteDraw(tex, start + dir * drawn, src, Color.White * fade, rot, origin, new Vector2(1f, wobble), SpriteEffects.None, 0);
                drawn += src.Width;
            }
            return false;
        }
    }
}
