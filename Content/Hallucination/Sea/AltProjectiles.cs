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
    // 알트린데에게 붙어 있는 탄의 공통 부분. ai[0] = 보스 번호
    public abstract class AltAttached : SeaProjectile
    {
        protected AltlindeBoss BossAt(float index)
        {
            int i = (int)index;
            return i >= 0 && i < Main.maxNPCs && Main.npc[i].active ? Main.npc[i].ModNPC as AltlindeBoss : null;
        }
    }

    // ================================================================
    //  불덩이. ai[0]이 1이면 돌진이 남기는 불씨 (천천히 퍼지다가 사라짐)
    // ================================================================
    public class AltFlame : SeaProjectile
    {
        public override string Texture => SeaBoss.Dir + "AltFlame";
        bool Ember => Projectile.ai[0] == 1f;

        public override void SetStaticDefaults() => Main.projFrames[Type] = 4;
        public override void SetDefaults() => Common(22, 260);

        public override void AI()
        {
            Age++;
            if (Ember)
            {
                if (Age == 1 && Projectile.timeLeft > 80)
                    Projectile.timeLeft = 80;
                Projectile.velocity *= 0.985f;
            }
            if (++Projectile.frameCounter >= 5)
            {
                Projectile.frameCounter = 0;
                Projectile.frame = (Projectile.frame + 1) % 4;
            }
            Projectile.rotation = Projectile.velocity.ToRotation();
            Lighting.AddLight(Projectile.Center, 0.8f, 0.4f, 0.15f);
        }

        public override bool CanHitPlayer(Player target) => Age > 8 && Projectile.timeLeft > 8;

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D tex = TextureAssets.Projectile[Type].Value;
            Rectangle frame = tex.Frame(1, 4, 0, Projectile.frame);
            Vector2 pos = Projectile.Center - Main.screenPosition, origin = new Vector2(42f, 18f);
            float a = Math.Min(1f, Age / 8f) * Math.Min(1f, Projectile.timeLeft / 15f);
            Main.EntitySpriteDraw(tex, pos - Projectile.velocity * 1.2f, frame, new Color(255, 90, 30, 0) * (0.35f * a), Projectile.rotation, origin, 1.2f, SpriteEffects.None, 0);
            Main.EntitySpriteDraw(tex, pos, frame, Color.White * a, Projectile.rotation, origin, 1f, SpriteEffects.None, 0);
            return false;
        }
    }

    // 불의 검기: 앞으로 날아가는 초승달
    public class AltWave : SeaProjectile
    {
        public override string Texture => SeaBoss.Dir + "AltWave";

        public override void SetDefaults() => Common(40, 110);

        public override void AI()
        {
            Age++;
            Projectile.rotation = Projectile.velocity.ToRotation();
            if (Main.rand.NextBool(2))
            {
                Vector2 n = Projectile.rotation.ToRotationVector2().RotatedBy(MathHelper.PiOver2);
                Dust d = Dust.NewDustPerfect(Projectile.Center + n * Main.rand.NextFloat(-90f, 90f), DustID.Torch, -Projectile.velocity * 0.15f, 0, default, 1.8f);
                d.noGravity = true;
            }
            Lighting.AddLight(Projectile.Center, 1f, 0.5f, 0.2f);
        }

        public override bool CanHitPlayer(Player target) => Projectile.timeLeft > 12;

        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        {
            Vector2 dir = Projectile.rotation.ToRotationVector2(), n = dir.RotatedBy(MathHelper.PiOver2);
            // 초승달의 가운데와 양 끝
            Vector2 mid = Projectile.Center + dir * 18f, a = Projectile.Center - dir * 14f - n * 88f, b = Projectile.Center - dir * 14f + n * 88f;
            return Touches(targetHitbox, a, mid, 26f) || Touches(targetHitbox, mid, b, 26f);
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D tex = TextureAssets.Projectile[Type].Value;
            Vector2 pos = Projectile.Center - Main.screenPosition, origin = new Vector2(70f, 112f);
            float a = Math.Min(1f, Age / 5f) * Math.Min(1f, Projectile.timeLeft / 20f);
            for (int i = 3; i >= 1; i--)
                Main.EntitySpriteDraw(tex, pos - Projectile.velocity * i * 1.1f, null, new Color(255, 100, 40, 0) * (0.32f / i * a), Projectile.rotation, origin, 1f - i * 0.05f, SpriteEffects.None, 0);
            Main.EntitySpriteDraw(tex, pos, null, Color.White * a, Projectile.rotation, origin, 1f, SpriteEffects.None, 0);
            return false;
        }
    }

    // ================================================================
    //  검에 닿는 판정 (그림은 보스가 그림). ai[0] 보스 번호, ai[1] 유지 시간
    // ================================================================
    public class AltSword : AltAttached
    {
        public override string Texture => SeaBoss.Dir + "AltFlame";
        public override void SetDefaults() => Common(10, 120);
        public override bool ShouldUpdatePosition() => false;

        public override void AI()
        {
            AltlindeBoss b = BossAt(Projectile.ai[0]);
            if (b == null || b.Fading || ++Age > Projectile.ai[1])
            {
                Projectile.Kill();
                return;
            }
            Projectile.Center = b.Chest;
            if (Main.dedServ)
                return;
            for (int i = 0; i < 2; i++)
            {
                Dust d = Dust.NewDustPerfect(Vector2.Lerp(b.Body.BladeStart, b.Body.BladeEnd, Main.rand.NextFloat()), DustID.Torch, Main.rand.NextVector2Circular(3f, 3f), 0, default, 2f);
                d.noGravity = true;
            }
        }

        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        {
            AltlindeBoss b = BossAt(Projectile.ai[0]);
            return b != null && Touches(targetHitbox, b.Body.BladeStart, b.Body.BladeEnd, 44f);
        }

        public override bool PreDraw(ref Color lightColor) => false;
    }

    // 돌진 경고선. ai[0] 각도, ai[1] 길이, ai[2] 시간
    public class AltWarn : SeaProjectile
    {
        public override string Texture => "Terraria/Images/MagicPixel";
        public override void SetDefaults() => Common(10, 90);
        public override bool ShouldUpdatePosition() => false;
        public override bool CanHitPlayer(Player target) => false;

        public override void AI()
        {
            if (++Age >= Projectile.ai[2])
                Projectile.Kill();
        }

        public override bool PreDraw(ref Color lightColor)
        {
            float k = Age / Math.Max(1f, Projectile.ai[2]), rot = Projectile.ai[0];
            Vector2 start = Projectile.Center - Main.screenPosition, n = (rot + MathHelper.PiOver2).ToRotationVector2() * 62f;
            Color c = new Color(255, 80, 50) * ((0.35f + 0.5f * k) * (0.6f + 0.4f * (float)Math.Sin(Age * 0.7f)));
            Line(start + n, rot, Projectile.ai[1], 2f + 2f * k, c);
            Line(start - n, rot, Projectile.ai[1], 2f + 2f * k, c);
            Line(start, rot, Projectile.ai[1] * k, 124f, new Color(255, 70, 30, 0) * (0.10f + 0.10f * k));
            return false;
        }
    }

    // 대참격 경고: 검이 지나갈 부채꼴. ai[0] 보스 번호, ai[1] 가운데 각도, ai[2] 시간
    public class AltArc : AltAttached
    {
        public override string Texture => "Terraria/Images/MagicPixel";
        public override void SetDefaults() => Common(10, 90);
        public override bool ShouldUpdatePosition() => false;
        public override bool CanHitPlayer(Player target) => false;

        public override void AI()
        {
            AltlindeBoss b = BossAt(Projectile.ai[0]);
            if (b == null || ++Age >= Projectile.ai[2])
            {
                Projectile.Kill();
                return;
            }
            Projectile.Center = b.Chest;
        }

        public override bool PreDraw(ref Color lightColor)
        {
            float k = Age / Math.Max(1f, Projectile.ai[2]);
            Vector2 start = Projectile.Center - Main.screenPosition;
            float blink = 0.6f + 0.4f * (float)Math.Sin(Age * 0.7f);
            const float Half = 1.35f, Inner = 90f, Radius = 520f;
            const int Rings = 17, Cuts = 18;
            float band = (Radius - Inner) / Rings;
            for (int r = 0; r <= Rings; r++)      // 안쪽부터 차오르는 부채꼴, 마지막 줄은 테두리
            {
                bool rim = r == Rings;
                if (!rim && r > Rings * k)
                    continue;
                float d = rim ? Radius : Inner + band * (r + 0.5f), seg = 2f * Half / Cuts;
                Color c = rim ? new Color(255, 90, 50) * ((0.4f + 0.5f * k) * blink) : new Color(255, 80, 30, 0) * (0.10f + 0.08f * k);
                for (int i = 0; i < Cuts; i++)
                {
                    float a = Projectile.ai[1] - Half + seg * (i + 0.5f), half = d * (float)Math.Tan(seg / 2f);
                    Line(start + a.ToRotationVector2() * d - (a + MathHelper.PiOver2).ToRotationVector2() * half, a + MathHelper.PiOver2, half * 2f, rim ? 3f + 2f * k : band, c);
                }
            }
            return false;
        }
    }

    // ================================================================
    //  칼날 날개: 플레이어 둘레에 원으로 늘어섰다가 차례로 꿰뚫고 지나감
    //   ai[0] 순서 (100 이상이면 2페이즈), ai[1] 보스 번호, ai[2] 원의 기울기
    // ================================================================
    public class AltBlade : AltAttached
    {
        public override string Texture => SeaBoss.Dir + "Alt_Blade";
        const int Gather = 55, Lock = 24, Fly = 48;
        const float Ring = 430f, Speed = 27f;

        int Index => (int)Projectile.ai[0] % 100;
        bool Fast => Projectile.ai[0] >= 100f;
        // 마주 보는 칼날이 짝을 지어 함께 날아감
        static int FireAt(int index, bool fast) => Gather + Lock + index % AltlindeRig.Blades * (fast ? 16 : 22);
        public static int LifeFor(int index, bool fast) => FireAt(AltlindeRig.Blades - 1, fast) + Fly;
        int Start => FireAt(Index, Fast);

        public override void SetDefaults() => Common(28, 400);
        public override bool ShouldUpdatePosition() => Age >= Start;

        public override void AI()
        {
            Age++;
            AltlindeBoss b = BossAt(Projectile.ai[1]);
            if (b == null || b.Fading || Age >= Start + Fly)
            {
                Projectile.Kill();
                return;
            }
            if (Age < Start - Lock)      // 플레이어 둘레를 돌며 안쪽을 겨눔
            {
                Player p = Main.player[Math.Clamp(b.NPC.target, 0, Main.maxPlayers - 1)];
                float a = Projectile.ai[2] + MathHelper.TwoPi * Index / (AltlindeRig.Blades * 2) + Age * 0.012f;
                Vector2 want = p.Center + a.ToRotationVector2() * Ring;
                Projectile.Center = Vector2.Lerp(Projectile.Center, want, MathHelper.Clamp(Age / Gather, 0.04f, 1f) * 0.35f);
                Projectile.rotation = Projectile.rotation.AngleLerp((p.Center - Projectile.Center).ToRotation(), 0.25f);
            }
            else if (Age == Start)
            {
                Projectile.velocity = Projectile.rotation.ToRotationVector2() * Speed;
                SoundEngine.PlaySound(SoundID.Item1 with { Pitch = -0.4f, Volume = 1.1f, MaxInstances = 4 }, Projectile.Center);
            }
            Lighting.AddLight(Projectile.Center, 0.6f, 0.25f, 0.15f);
        }

        public override bool CanHitPlayer(Player target) => Age >= Start;

        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        {
            Vector2 dir = Projectile.rotation.ToRotationVector2();
            return Touches(targetHitbox, Projectile.Center - dir * 80f, Projectile.Center + dir * 100f, 26f);
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D tex = TextureAssets.Projectile[Type].Value;
            Vector2 pos = Projectile.Center - Main.screenPosition, origin = tex.Size() / 2f;
            float rot = Projectile.rotation;
            if (Age >= Start - Lock && Age < Start)
            {
                float k = (Age - Start + Lock) / Lock;
                Line(pos, rot, 1300f, 2f + 2f * k, new Color(255, 80, 50) * (0.3f + 0.5f * k));
                pos += Main.rand.NextVector2Circular(2f, 2f);
            }
            float a = Math.Min(1f, (Start + Fly - Age) / 10f);
            if (Age >= Start)
                for (int i = 3; i >= 1; i--)
                    Main.EntitySpriteDraw(tex, pos - Projectile.velocity * i * 0.9f, null, new Color(255, 90, 40, 0) * (0.35f / i * a), rot, origin, 1.1f, SpriteEffects.None, 0);
            Main.EntitySpriteDraw(tex, pos, null, Color.White * a, rot, origin, 1.1f, SpriteEffects.None, 0);
            return false;
        }
    }

    // ================================================================
    //  불기둥: 세로 경고선 → 아래에서 위로 솟구침
    // ================================================================
    public class AltPillar : SeaProjectile
    {
        const int Warn = 58, Rise = 10, Burn = 30;
        const float Half = 1150f, Width = 92f;
        public override string Texture => SeaBoss.Dir + "AltFlame";

        public override void SetStaticDefaults() => Main.projFrames[Type] = 4;
        public override void SetDefaults() => Common(10, 160);
        public override bool ShouldUpdatePosition() => false;

        float Height => MathHelper.Clamp((Age - Warn) / Rise, 0f, 1f) * Half * 2f;

        public override void AI()
        {
            Age++;
            if (Age == Warn)
                SoundEngine.PlaySound(SoundID.Item34 with { Pitch = -0.1f, Volume = 0.8f, MaxInstances = 2 }, Projectile.Center);
            if (Age >= Warn + Rise + Burn)
                Projectile.Kill();
        }

        public override bool CanHitPlayer(Player target) => Age > Warn && Age < Warn + Rise + Burn - 8;

        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        {
            Vector2 foot = Projectile.Center + new Vector2(0f, Half);
            return Height > 0f && Touches(targetHitbox, foot, foot - new Vector2(0f, Height), Width * 0.72f);
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Vector2 foot = Projectile.Center + new Vector2(0f, Half) - Main.screenPosition;
            const float Up = -MathHelper.PiOver2;
            if (Age <= Warn)
            {
                float k = Age / Warn;
                Color c = new Color(255, 100, 50) * ((0.25f + 0.5f * k) * (0.6f + 0.4f * (float)Math.Sin(Age * 0.5f)));
                Line(foot - new Vector2(Width / 2f, 0f), Up, Half * 2f, 2f, c);
                Line(foot + new Vector2(Width / 2f, 0f), Up, Half * 2f, 2f, c);
                Line(foot, Up, Half * 2f, Width * k, new Color(255, 80, 30, 0) * 0.13f);
                return false;
            }
            float fade = Math.Min(1f, (Warn + Rise + Burn - Age) / 10f), h = Height;
            Line(foot, Up, h, Width * 1.25f * fade, new Color(190, 30, 10, 0) * (0.45f * fade));
            Line(foot, Up, h, Width * 0.8f * fade, new Color(255, 110, 30, 0) * (0.65f * fade));
            Line(foot, Up, h, Width * 0.38f * fade, new Color(255, 225, 130, 0) * (0.9f * fade));
            Texture2D tex = TextureAssets.Projectile[Type].Value;
            int seed = (int)(Projectile.Center.X / 7f);
            for (int i = 0; i < 44; i++)     // 기둥을 타고 오르는 불꽃
            {
                float d = (i * 52f + Age * 34f + i * i * 17 % 40) % (Half * 2f);
                if (d > h) continue;
                float x = (float)Math.Sin(i * 2.4f + seed + Age * 0.2f) * Width * 0.36f;
                Main.EntitySpriteDraw(tex, foot + new Vector2(x, -d), tex.Frame(1, 4, 0, (i + (int)Age / 4) % 4), new Color(255, 170, 90, 0) * (0.55f * fade), Up, new Vector2(30f, 18f), new Vector2(3.4f, 1.5f), SpriteEffects.None, 0);
            }
            return false;
        }
    }
}
