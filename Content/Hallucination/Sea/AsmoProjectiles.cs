using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace fisola.Content.Hallucination.Sea
{
    // 두 보스의 탄이 함께 쓰는 기본값
    public abstract class SeaProjectile : ModProjectile
    {
        protected ref float Age => ref Projectile.localAI[0];

        protected void Common(int size, int time)
        {
            Projectile.width = size;
            Projectile.height = size;
            Projectile.hostile = true;
            Projectile.friendly = false;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.penetrate = -1;
            Projectile.timeLeft = time;
        }

        protected static void Line(Vector2 from, float rot, float length, float thick, Color c) =>
            Main.EntitySpriteDraw(TextureAssets.MagicPixel.Value, from, new Rectangle(0, 0, 1, 1), c, rot, new Vector2(0f, 0.5f), new Vector2(length, thick), SpriteEffects.None, 0);

        protected static bool Touches(Rectangle target, Vector2 a, Vector2 b, float width)
        {
            float _ = 0f;
            return Collision.CheckAABBvLineCollision(target.TopLeft(), target.Size(), a, b, width, ref _);
        }
    }

    // ================================================================
    //  눈물: 곧게 날아가는 탄. 나타나는 동안(12틱)은 아프지 않음
    // ================================================================
    public class AsmoTear : SeaProjectile
    {
        public override string Texture => SeaBoss.Dir + "AsmoTear";

        public override void SetDefaults() => Common(20, 300);

        public override void AI()
        {
            Age++;
            Projectile.rotation = Projectile.velocity.ToRotation();
            Lighting.AddLight(Projectile.Center, 0.5f, 0.25f, 0.55f);
        }

        public override bool CanHitPlayer(Player target) => Age > 12;

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D tex = TextureAssets.Projectile[Type].Value;
            Vector2 pos = Projectile.Center - Main.screenPosition, origin = new Vector2(38f, 14f);
            float a = Math.Min(1f, Age / 12f) * Math.Min(1f, Projectile.timeLeft / 15f);
            for (int i = 3; i >= 1; i--)
                Main.EntitySpriteDraw(tex, pos - Projectile.velocity * i * 0.9f, null, new Color(200, 90, 230, 0) * (0.35f / i * a), Projectile.rotation, origin, 1f, SpriteEffects.None, 0);
            Main.EntitySpriteDraw(tex, pos, null, Color.White * a, Projectile.rotation, origin, 1f, SpriteEffects.None, 0);
            return false;
        }
    }

    // ================================================================
    //  촉수 창: 경고선 → 촉수가 뻗어 나왔다가 돌아감. ai[0] 각도, ai[1] 경고 시간
    // ================================================================
    public class AsmoLance : SeaProjectile
    {
        const float Length = 1280f, Width = 30f, Link = 36f;
        const int Out = 9, Hold = 16, Back = 14;
        public override string Texture => SeaBoss.Dir + "Asmo_Links";

        int Warn => (int)Projectile.ai[1];
        float Reach
        {
            get
            {
                float t = Age - Warn;
                if (t <= 0f) return 0f;
                if (t < Out) return Length * (float)Math.Sin(t / Out * MathHelper.PiOver2);
                if (t < Out + Hold) return Length;
                return Length * Math.Max(0f, 1f - (t - Out - Hold) / Back);
            }
        }

        public override void SetDefaults() => Common(10, 200);
        public override bool ShouldUpdatePosition() => false;

        public override void AI()
        {
            Age++;
            if (Age == Warn + 1)
                SoundEngine.PlaySound(SoundID.Item153 with { Pitch = -0.5f, Volume = 0.8f, MaxInstances = 3 }, Projectile.Center + Projectile.ai[0].ToRotationVector2() * 640f);
            if (Age >= Warn + Out + Hold + Back)
                Projectile.Kill();
        }

        public override bool CanHitPlayer(Player target) => Reach > 0f && Age < Warn + Out + Hold;

        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
            Reach > 0f && Touches(targetHitbox, Projectile.Center, Projectile.Center + Projectile.ai[0].ToRotationVector2() * Reach, Width);

        public override bool PreDraw(ref Color lightColor)
        {
            float rot = Projectile.ai[0], reach = Reach;
            Vector2 dir = rot.ToRotationVector2(), start = Projectile.Center - Main.screenPosition;
            if (Age <= Warn)
            {
                float k = Age / Warn, blink = 0.6f + 0.4f * (float)Math.Sin(Age * 0.55f);
                Line(start, rot, Length, 2f + 2f * k, new Color(255, 110, 215) * ((0.25f + 0.55f * k) * blink));
                Line(start, rot, Length, 16f * k, new Color(150, 60, 220, 0) * (0.16f * k));
                return false;
            }
            Texture2D tex = TextureAssets.Projectile[Type].Value;
            int n = (int)(reach / Link);
            Vector2 side = dir.RotatedBy(MathHelper.PiOver2);
            // 끝에서부터 놓아서 끝은 언제나 침이 됨
            for (int i = n; i >= 0; i--)
            {
                float d = reach - i * Link;
                Vector2 pos = start + dir * d + side * (float)Math.Sin(d * 0.012f + Age * 0.5f) * 7f * Math.Min(1f, i / 6f);
                int f = i == 0 ? 4 : i % 2;
                Main.EntitySpriteDraw(tex, pos, tex.Frame(1, 5, 0, f), Color.White, rot, new Vector2(20f, 24f), new Vector2(1f, i == 0 ? 1.5f : 1.1f), SpriteEffects.None, 0);
            }
            return false;
        }
    }

    // ================================================================
    //  작은 해파리: 플레이어 둘레로 다가와 맴돌다가, 붉게 깜빡인 뒤 눈물을 사방으로 흩뿌림
    //   ai[0] 순서, ai[1] 전체 수, ai[2] 1이면 2페이즈
    // ================================================================
    public class AsmoJelly : SeaProjectile
    {
        const int Drift = 150, Alarm = 34;
        public override string Texture => SeaBoss.Dir + "AsmoJelly";

        public override void SetStaticDefaults() => Main.projFrames[Type] = 4;
        public override void SetDefaults() => Common(38, 400);

        int Burst => Drift + (int)Projectile.ai[0] * 7;

        public override void AI()
        {
            Age++;
            if (++Projectile.frameCounter >= 8)
            {
                Projectile.frameCounter = 0;
                Projectile.frame = (Projectile.frame + 1) % 4;
            }
            int who = Player.FindClosest(Projectile.position, Projectile.width, Projectile.height);
            Player p = Main.player[who];
            if (Age < Burst - Alarm)
            {
                // 플레이어 둘레에 고르게 자리를 잡고 천천히 돎
                float a = MathHelper.TwoPi * Projectile.ai[0] / Math.Max(1f, Projectile.ai[1]) + Age * 0.008f;
                Vector2 want = p.Center + a.ToRotationVector2() * new Vector2(330f, 270f);
                Vector2 d = want - Projectile.Center;
                Vector2 v = d.SafeNormalize(Vector2.Zero) * Math.Min(9f, d.Length() / 14f);
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, v, 0.05f);
            }
            else
                Projectile.velocity *= 0.86f;
            Projectile.rotation = MathHelper.Clamp(Projectile.velocity.X * 0.04f, -0.5f, 0.5f);
            Lighting.AddLight(Projectile.Center, 0.4f, 0.2f, 0.5f);

            if (Age < Burst)
                return;
            SoundEngine.PlaySound(SoundID.Item112 with { Pitch = -0.1f, Volume = 0.7f, MaxInstances = 4 }, Projectile.Center);
            if (Projectile.owner == Main.myPlayer)
            {
                int n = Projectile.ai[2] == 1f ? 7 : 5;
                float off = Main.rand.NextFloat(MathHelper.TwoPi);
                for (int i = 0; i < n; i++)
                    Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, (off + MathHelper.TwoPi * i / n).ToRotationVector2() * 6.2f,
                        ModContent.ProjectileType<AsmoTear>(), Projectile.damage, 0f, Main.myPlayer);
            }
            for (int i = 0; i < 24; i++)
            {
                Dust dust = Dust.NewDustPerfect(Projectile.Center, DustID.PinkTorch, Main.rand.NextVector2Circular(7f, 7f), 0, default, 1.6f);
                dust.noGravity = true;
            }
            Projectile.Kill();
        }

        public override bool CanHitPlayer(Player target) => Age > 30;

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D tex = TextureAssets.Projectile[Type].Value;
            Rectangle frame = tex.Frame(1, 4, 0, Projectile.frame);
            Vector2 pos = Projectile.Center - Main.screenPosition;
            bool alarm = Age >= Burst - Alarm;
            if (alarm)
                pos += Main.rand.NextVector2Circular(2f, 2f);
            Main.EntitySpriteDraw(tex, pos, frame, Color.White, Projectile.rotation, frame.Size() / 2f, 1f, SpriteEffects.None, 0);
            if (alarm)
            {
                float k = (Age - Burst + Alarm) / Alarm;
                float blink = (int)Age / 4 % 2 == 0 ? 0.9f : 0.25f;
                Main.EntitySpriteDraw(tex, pos, frame, new Color(255, 70, 130, 0) * (blink * (0.4f + 0.6f * k)), Projectile.rotation, frame.Size() / 2f, 1f + 0.25f * k, SpriteEffects.None, 0);
            }
            return false;
        }
    }

    // ================================================================
    //  가시관: 플레이어를 둘러싼 가시 고리가 서서히 좁아짐. ai[0] 노리는 플레이어, ai[1] 1이면 2페이즈
    //   처음 50틱은 흐릿한 채 플레이어를 따라가고, 그 뒤로 제자리에 단단해짐
    // ================================================================
    public class AsmoCrown : SeaProjectile
    {
        public const int Follow = 50, Total = 350;
        const float Start = 660f, End = 340f, Width = 34f, Link = 38f;
        public override string Texture => SeaBoss.Dir + "Asmo_Links";

        public override void SetDefaults() => Common(10, Total + 10);
        public override bool ShouldUpdatePosition() => false;

        float Radius => MathHelper.Lerp(Start, Projectile.ai[1] == 1f ? End - 40f : End, MathHelper.Clamp((Age - Follow - 30f) / 200f, 0f, 1f));
        bool Solid => Age > Follow + 30 && Age < Total - 25;

        public override void AI()
        {
            Age++;
            Player p = Main.player[(int)MathHelper.Clamp(Projectile.ai[0], 0, Main.maxPlayers - 1)];
            if (Age < Follow && p.active)
                Projectile.Center = p.Center;
            if (Age == Follow + 30)
                SoundEngine.PlaySound(SoundID.Item101 with { Pitch = -0.5f }, Projectile.Center);
            if (Age >= Total || !NPC.AnyNPCs(ModContent.NPCType<AsmodeiusBoss>()))
                Projectile.Kill();
        }

        public override bool CanHitPlayer(Player target) => Solid;

        // 고리의 띠에 닿았는지: 몸에서 가장 가까운 곳과 가장 먼 곳 사이에 띠가 있으면 닿음
        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        {
            if (!Solid)
                return false;
            float d = Vector2.Distance(targetHitbox.Center.ToVector2(), Projectile.Center);
            return Math.Abs(d - Radius) < Width / 2f + 14f;
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D tex = TextureAssets.Projectile[Type].Value;
            float r = Radius;
            float alpha = Solid ? 1f : Age >= Total - 25 ? Math.Max(0f, (Total - Age) / 25f) : 0.18f + 0.5f * Age / (Follow + 30f) * (0.6f + 0.4f * (float)Math.Sin(Age * 0.5f));
            int n = (int)(MathHelper.TwoPi * r / Link);
            float turn = Age * 0.004f;
            Vector2 c = Projectile.Center - Main.screenPosition;
            for (int i = 0; i < n; i++)
            {
                float a = MathHelper.TwoPi * i / n + turn;
                Vector2 dir = a.ToRotationVector2();
                if (i % 2 == 0)     // 가시: 안쪽과 바깥쪽을 번갈아 봄
                {
                    bool inside = i % 4 == 0;
                    Main.EntitySpriteDraw(tex, c + dir * (r + (inside ? -4f : 4f)), tex.Frame(1, 5, 0, 4), Color.White * alpha, inside ? a + MathHelper.Pi : a, new Vector2(14f, 24f), 1.15f, SpriteEffects.None, 0);
                }
                Main.EntitySpriteDraw(tex, c + dir * r, tex.Frame(1, 5, 0, i % 3 == 0 ? 3 : 2), Color.White * alpha, a + MathHelper.PiOver2, new Vector2(20f, 24f), new Vector2(1.08f, 1.5f), SpriteEffects.None, 0);
            }
            return false;
        }
    }

    // ================================================================
    //  좁혀지는 시선: 두 눈에서 나온 빛이 양옆에서 가운데로 좁혀 옴. 가운데는 끝까지 비어 있음
    //   ai[0] 보스 번호, ai[1] 쪽(-1/1), ai[2] 가운데 각도
    // ================================================================
    public class AsmoGaze : SeaProjectile
    {
        public const int Warn = 50, Close = 95, Hold = 80, Total = Warn + Close + Hold + 14;
        const float Length = 2400f, Width = 34f, Wide = 1.25f, Narrow = 0.30f;
        public override string Texture => "Terraria/Images/MagicPixel";

        public override void SetDefaults() => Common(10, Total + 10);
        public override bool ShouldUpdatePosition() => false;

        AsmodeiusBoss Boss
        {
            get
            {
                int i = (int)Projectile.ai[0];
                return i >= 0 && i < Main.maxNPCs && Main.npc[i].active ? Main.npc[i].ModNPC as AsmodeiusBoss : null;
            }
        }

        bool Firing => Age >= Warn && Age < Total - 14;
        float Angle => Projectile.ai[2] + Projectile.ai[1] * -1f * MathHelper.Lerp(Wide, Narrow, MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp((Age - Warn) / Close, 0f, 1f)));

        public override void AI()
        {
            Age++;
            AsmodeiusBoss b = Boss;
            if (b == null || b.Fading || Age >= Total)
            {
                Projectile.Kill();
                return;
            }
            Projectile.Center = b.GazeEye((int)Projectile.ai[1]);
            if (Age == Warn && Projectile.ai[1] > 0f)
                SoundEngine.PlaySound(SoundID.Zombie104 with { Pitch = -0.2f, Volume = 0.8f }, Projectile.Center);
        }

        public override bool CanHitPlayer(Player target) => Firing;

        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
            Firing && Touches(targetHitbox, Projectile.Center, Projectile.Center + Angle.ToRotationVector2() * Length, Width);

        public override bool PreDraw(ref Color lightColor)
        {
            Vector2 start = Projectile.Center - Main.screenPosition;
            float rot = Angle;
            if (Age < Warn)
            {
                float k = Age / Warn;
                Line(start, rot, Length, 2f + 2f * k, new Color(255, 170, 90) * ((0.3f + 0.5f * k) * (0.6f + 0.4f * (float)Math.Sin(Age * 0.6f))));
                return false;
            }
            float fade = Math.Min(1f, (Age - Warn + 1f) / 6f) * Math.Min(1f, (Total - Age) / 14f);
            float w = Width * (1f + 0.12f * (float)Math.Sin(Age * 0.9f)) * fade;
            Line(start, rot, Length, w * 1.9f, new Color(170, 40, 200, 0) * (0.35f * fade));
            Line(start, rot, Length, w * 1.15f, new Color(255, 90, 170, 0) * (0.7f * fade));
            Line(start, rot, Length, w * 0.62f, new Color(255, 190, 90, 0) * (0.9f * fade));
            Line(start, rot, Length, w * 0.26f, Color.White * fade);
            return false;
        }
    }
}
