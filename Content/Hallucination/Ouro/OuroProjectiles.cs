using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace fisola.Content.Hallucination.Ouro
{
    // ================================================================
    //  우로보로스의 탄: 비늘 / 눈알
    //   ai[0] 종류, ai[1] 깨졌을 때 꺾이는 각도, ai[2] 1이면 깨진 탄
    //   깨진 탄은 날아가다 멈추고, 새 방향으로 얇은 경고선을 보인 뒤 다시 날아갑니다.
    // ================================================================
    public class OuroShot : ModProjectile
    {
        public const int Scale = 0, Eye = 1;
        const int StopAt = 30, HoldTicks = 32;

        public override string Texture => "fisola/Content/Hallucination/Ouro/OuroShot";   // 위: 비늘, 아래: 눈알

        int Kind => (int)Projectile.ai[0];
        bool Broken => Projectile.ai[2] == 1f;
        ref float Age => ref Projectile.localAI[0];
        bool Holding => Broken && Age >= StopAt && Age < StopAt + HoldTicks;
        float heldAngle, heldSpeed;

        public override void SetStaticDefaults() => Main.projFrames[Type] = 2;

        public override void SetDefaults()
        {
            Projectile.width = 18;
            Projectile.height = 18;
            Projectile.hostile = true;
            Projectile.friendly = false;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.penetrate = -1;
            Projectile.timeLeft = 300;
        }

        public override void AI()
        {
            Age++;
            if (Broken && Age == StopAt)
            {
                heldAngle = Projectile.velocity.ToRotation() + Projectile.ai[1];
                heldSpeed = Math.Max(7f, Projectile.velocity.Length()) * 1.15f;
                Projectile.velocity = Vector2.Zero;
            }
            if (Broken && Age == StopAt + HoldTicks)
                Projectile.velocity = heldAngle.ToRotationVector2() * heldSpeed;

            if (!Holding)
            {
                if (Kind == Scale)
                {
                    if (Projectile.velocity.Length() < 13f)
                        Projectile.velocity *= 1.018f;   // 천천히 나와서 점점 빨라짐
                }
                else if (!Broken && Age > 12 && Age < 85)
                {
                    // 눈알: 잠시 동안만 살짝 따라옴
                    int t = Player.FindClosest(Projectile.position, Projectile.width, Projectile.height);
                    Vector2 want = (Main.player[t].Center - Projectile.Center).SafeNormalize(Vector2.UnitY) * 7f;
                    Projectile.velocity = Vector2.Lerp(Projectile.velocity, want, 0.02f);
                }
                Projectile.rotation = Projectile.velocity.ToRotation();
            }
            else
                Projectile.rotation = MathHelper.Lerp(Projectile.rotation, heldAngle, 0.2f);
            Lighting.AddLight(Projectile.Center, Broken ? new Vector3(0.5f, 0.2f, 0.5f) : new Vector3(0.45f, 0.4f, 0.2f));
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D tex = TextureAssets.Projectile[Type].Value;
            Rectangle frame = tex.Frame(1, 2, 0, Kind);
            Vector2 pos = Projectile.Center - Main.screenPosition;
            if (Holding)
            {
                float k = (Age - StopAt) / HoldTicks;
                Main.EntitySpriteDraw(TextureAssets.MagicPixel.Value, pos, new Rectangle(0, 0, 1, 1), new Color(255, 90, 190) * (0.25f + 0.45f * k),
                    heldAngle, new Vector2(0f, 0.5f), new Vector2(420f, 2f), SpriteEffects.None, 0);
                pos += Main.rand.NextVector2Circular(2f, 2f);
            }
            if (Broken)
            {
                Main.EntitySpriteDraw(tex, pos + new Vector2(-4f, 0f), frame, new Color(255, 60, 170, 0) * 0.8f, Projectile.rotation, frame.Size() / 2f, 1f, SpriteEffects.None, 0);
                Main.EntitySpriteDraw(tex, pos + new Vector2(4f, 0f), frame, new Color(50, 230, 255, 0) * 0.8f, Projectile.rotation, frame.Size() / 2f, 1f, SpriteEffects.None, 0);
            }
            else
                for (int i = 3; i >= 1; i--)
                    Main.EntitySpriteDraw(tex, pos - Projectile.velocity * i * 0.7f, frame, new Color(230, 200, 120, 0) * (0.3f / i), Projectile.rotation, frame.Size() / 2f, 1f, SpriteEffects.None, 0);
            Main.EntitySpriteDraw(tex, pos, frame, Color.White, Projectile.rotation, frame.Size() / 2f, 1f, SpriteEffects.None, 0);
            return false;
        }
    }

    // ================================================================
    //  레이저와 경고선. 고리 한가운데에 붙어 있음
    //   ai[0] 각도, ai[1] 종류, ai[2] 구르기 경고에서 고리의 반지름
    // ================================================================
    public class OuroBeam : ModProjectile
    {
        public const int Ray = 0, BrokenRay = 1, RollWarn = 2;
        const float Length = 2200f, Width = 26f;
        public override string Texture => "Terraria/Images/MagicPixel";

        int Kind => (int)Projectile.ai[1];
        int Warn => Kind == RollWarn ? 48 : 52;
        int Fire => Kind == RollWarn ? 0 : 26;
        ref float Time => ref Projectile.localAI[0];
        // 깨진 레이저는 가운데가 군데군데 끊겨 있어서 그 틈으로 지나갈 수 있음
        const float Dash = 260f, Gap = 170f;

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
        }

        public override bool ShouldUpdatePosition() => false;

        public override void AI()
        {
            int i = NPC.FindFirstNPC(ModContent.NPCType<Ouroboros>());
            if (i >= 0 && Main.npc[i].ModNPC is Ouroboros o)
                Projectile.Center = o.RingCenter;
            else
                Projectile.Kill();
            if (Time == 0)
                SoundEngine.PlaySound(SoundID.Item15 with { Volume = 0.5f, Pitch = -0.3f }, Projectile.Center);
            Time++;
            if (Time == Warn && Kind != RollWarn)
                SoundEngine.PlaySound(SoundID.Item33 with { Volume = 0.7f, Pitch = Kind == BrokenRay ? 0.5f : -0.4f }, Projectile.Center);
            if (Time >= Warn + Fire)
                Projectile.Kill();
        }

        bool Firing => Kind != RollWarn && Time >= Warn;
        public override bool CanHitPlayer(Player target) => Firing;

        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        {
            if (!Firing)
                return false;
            Vector2 dir = Projectile.ai[0].ToRotationVector2();
            float _ = 0f;
            if (Kind == Ray)
                return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), Projectile.Center + dir * 40f, Projectile.Center + dir * Length, Width, ref _);
            for (float d = 40f; d < Length; d += Dash + Gap)
                if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), Projectile.Center + dir * d, Projectile.Center + dir * (d + Dash), Width, ref _))
                    return true;
            return false;
        }

        static void Line(Vector2 from, float rot, float length, float thick, Color c) =>
            Main.EntitySpriteDraw(TextureAssets.MagicPixel.Value, from, new Rectangle(0, 0, 1, 1), c, rot, new Vector2(0f, 0.5f), new Vector2(length, thick), SpriteEffects.None, 0);

        public override bool PreDraw(ref Color lightColor)
        {
            float rot = Projectile.ai[0];
            Vector2 dir = rot.ToRotationVector2();
            Vector2 start = Projectile.Center - Main.screenPosition;
            if (!Firing)
            {
                float k = Time / Warn;
                float blink = 0.55f + 0.45f * (float)Math.Sin(Time * 0.6f);
                if (Kind == RollWarn)
                {
                    // 고리의 위아래 가장자리가 지나갈 두 줄
                    Vector2 n = dir.RotatedBy(MathHelper.PiOver2) * Projectile.ai[2];
                    Color red = new Color(255, 90, 80) * (0.35f + 0.5f * k) * blink;
                    Line(start + n, rot, Length, 2f + 3f * k, red);
                    Line(start - n, rot, Length, 2f + 3f * k, red);
                }
                else
                    Segmented(start, dir, rot, 2f + 2f * k, (Kind == Ray ? new Color(255, 225, 150) : new Color(255, 90, 190)) * (0.3f + 0.45f * k) * blink);
                return false;
            }
            float fade = Math.Min(1f, (Warn + Fire - Time) / 8f) * Math.Min(1f, (Time - Warn + 1) / 4f);
            float w = Width * (1f + 0.1f * (float)Math.Sin(Time * 1.4f)) * fade;
            Color outer = Kind == Ray ? new Color(200, 140, 50, 0) : new Color(220, 40, 160, 0);
            Color mid = Kind == Ray ? new Color(255, 215, 120, 0) : new Color(90, 230, 255, 0);
            Segmented(start, dir, rot, w * 1.5f, outer * 0.45f * fade);
            Segmented(start, dir, rot, w, mid * 0.75f * fade);
            Segmented(start, dir, rot, w * 0.4f, Color.White * fade);
            return false;
        }

        void Segmented(Vector2 start, Vector2 dir, float rot, float thick, Color c)
        {
            if (Kind != BrokenRay)
            {
                Line(start + dir * 40f, rot, Length, thick, c);
                return;
            }
            for (float d = 40f; d < Length; d += Dash + Gap)
                Line(start + dir * d, rot, Dash, thick, c);
        }
    }
}
