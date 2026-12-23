using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;
using fisola.Items;
using fisola.Content.Skill;

namespace fisola.Content.Projectiles
{
    // serpent를 들고 있는 동안 플레이어 주위를 맴도는 마스코트
    public class mascot : ModProjectile
    {
        // 이 발사체의 기본 이미지 (이미 필요한 슬래시 이미지를 빌려 씀. 실제 그리기는 아래 PreDraw에서 직접 함)
        public override string Texture => "fisola/Content/Projectiles/small_slash";

        // ===== 동작 종류 (다른 코드에서 mascot.Play(플레이어, mascot.ActionSpin) 처럼 부름) =====
        public const int ActionIdle = 0;
        public const int ActionSpin = 1;     // 돌진할 때
        public const int ActionDefense = 2;  // 보호막(베리어)이 생길 때
        public const int ActionSing = 3;     // 물방울 스킬을 쓸 때

        // ===== 조정하기 쉬운 숫자들 =====
        const float OrbitRadiusX = 90f;        // 좌우로 도는 반지름 (클수록 멀리 돔)
        const float OrbitRadiusY = 40f;        // 위아래로 도는 반지름
        const float OrbitCenterYOffset = -30f; // 도는 중심을 플레이어보다 얼마나 위로 둘지 (마이너스 = 위)
        const float OrbitSpeed = 0.03f;        // 도는 속도 (클수록 빠름)
        const float FollowLerp = 0.15f;        // 따라가는 부드러움 (0~1, 작을수록 느긋하게 따라감)
        const float DrawScale = 0.3f;          // 마스코트 크기 (이미지가 커서 줄여서 그림)
        const float DrawFootOffset = 25f;      // 그림 위치 보정 (발끝 기준)
        const int FrameTicks = 12;             // 평소(idle) 한 컷이 유지되는 시간 (60 = 1초)

        // 동작별 속도 (한 컷이 유지되는 시간과 반복 횟수)
        const int SpinStepTicks = 5;           // 돌기: 한 컷 5틱, 2바퀴 = 약 0.67초
        const int SpinLoops = 2;
        const int SingStepTicks = 10;          // 노래: 한 컷 10틱, 3번 반복 = 2초 (물방울이 지나가는 시간과 같음)
        const int SingLoops = 3;

        // 사용할 이미지들 (동작 번호 순서)
        static readonly string[][] Paths =
        {
            new[] // 0: idle
            {
                "fisola/Content/Mascot/idle_01",
                "fisola/Content/Mascot/idle_02",
                "fisola/Content/Mascot/idle_03",
                "fisola/Content/Mascot/idle_04",
            },
            new[] // 1: spin
            {
                "fisola/Content/Mascot/spin_01",
                "fisola/Content/Mascot/spin_02",
                "fisola/Content/Mascot/spin_03",
            },
            new[] // 2: defense
            {
                "fisola/Content/Mascot/defense_01",
                "fisola/Content/Mascot/defense_02",
                "fisola/Content/Mascot/defense_03",
            },
            new[] // 3: sing
            {
                "fisola/Content/Mascot/sing_01",
                "fisola/Content/Mascot/sing_02",
                "fisola/Content/Mascot/sing_03",
            },
        };

        // 평소 재생 순서: 1 → 2 → 3 → 4 → 3 → 2 → (반복)
        static readonly int[] IdleOrder = { 0, 1, 2, 3, 2, 1 };

        // 동작 한 컷의 정보: 몇 번째 이미지를, 몇 틱 동안, 좌우 반전해서 보여줄지
        struct Step
        {
            public int Frame;
            public int Ticks;
            public bool Flip;
            public Step(int frame, int ticks, bool flip = false) { Frame = frame; Ticks = ticks; Flip = flip; }
        }

        static Step[] Repeat(int times, params Step[] steps)
        {
            var list = new Step[steps.Length * times];
            for (int i = 0; i < list.Length; i++)
                list[i] = steps[i % steps.Length];
            return list;
        }

        // 동작별 재생 순서 (끝나면 자동으로 idle로 돌아감)
        static readonly Step[][] Sequences =
        {
            null, // 0: idle은 위의 IdleOrder로 따로 처리

            // 1: spin - 정면 → 옆 → 뒷모습 → 옆(좌우 반전) → 정면, 이렇게 한 바퀴를 SpinLoops번
            Repeat(SpinLoops,
                new Step(0, SpinStepTicks), new Step(1, SpinStepTicks),
                new Step(2, SpinStepTicks), new Step(1, SpinStepTicks, true)),

            // 2: depense - 두 손 모음 → 팔 펼치기 → 활짝(잠깐 유지) → 되돌아옴
            new[]
            {
                new Step(0, 8), new Step(1, 8), new Step(2, 36), new Step(1, 8), new Step(0, 8),
            },

            // 3: sing - 노래하는 세 컷을 SingLoops번 반복
            Repeat(SingLoops,
                new Step(0, SingStepTicks), new Step(1, SingStepTicks),
                new Step(2, SingStepTicks), new Step(1, SingStepTicks)),
        };

        static Asset<Texture2D>[][] textures;
        static bool loadTried;

        // 다른 코드에서 마스코트에게 동작을 시킴 (마스코트가 없으면 아무 일도 일어나지 않음)
        public static void Play(Player owner, int action)
        {
            if (owner.whoAmI != Main.myPlayer)
                return;

            int type = ModContent.ProjectileType<mascot>();
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (!p.active || p.type != type || p.owner != owner.whoAmI)
                    continue;

                p.ai[0] = action;   // 어떤 동작인지
                p.ai[1] += 1f;      // 신호 번호: 같은 동작을 연달아 시켜도 새로 시작되게 함
                p.netUpdate = true; // 멀티플레이에서 다른 사람 화면에도 알림
                return;
            }
        }

        static bool TryGetStep(Step[] sequence, int tick, out Step step)
        {
            foreach (Step s in sequence)
            {
                if (tick < s.Ticks)
                {
                    step = s;
                    return true;
                }
                tick -= s.Ticks;
            }
            step = default;
            return false;
        }

        // 모드를 켤 때가 아니라, 처음 그릴 때 이미지를 불러옴
        // (이미지가 없거나 문제가 있어도 모드 전체가 꺼지지 않도록)
        static void EnsureLoaded(Mod mod)
        {
            if (loadTried)
                return;
            loadTried = true;

            textures = new Asset<Texture2D>[Paths.Length][];
            for (int a = 0; a < Paths.Length; a++)
            {
                textures[a] = new Asset<Texture2D>[Paths[a].Length];
                for (int i = 0; i < Paths[a].Length; i++)
                {
                    try
                    {
                        if (ModContent.HasAsset(Paths[a][i]))
                            textures[a][i] = ModContent.Request<Texture2D>(Paths[a][i], AssetRequestMode.ImmediateLoad);
                        else
                            mod.Logger.Warn("마스코트 이미지를 찾지 못함: " + Paths[a][i]);
                    }
                    catch (Exception e)
                    {
                        mod.Logger.Warn("마스코트 이미지를 불러오지 못함: " + Paths[a][i] + " / " + e.Message);
                    }
                }
            }
        }

        public override void Unload()
        {
            textures = null;
            loadTried = false;
        }

        public override void SetDefaults()
        {
            Projectile.width = 40;
            Projectile.height = 40;
            Projectile.friendly = false;     // 공격하지 않음
            Projectile.hostile = false;
            Projectile.tileCollide = false;  // 벽을 통과
            Projectile.ignoreWater = true;
            Projectile.penetrate = -1;
            Projectile.timeLeft = 2;         // AI에서 계속 갱신해서 유지시킴
            Projectile.netImportant = true;  // 멀티플레이에서 소환/제거가 동기화되도록
        }

        public override void AI()
        {
            Player owner = Main.player[Projectile.owner];

            // 주인이 게임에서 나갔으면 제거
            if (!owner.active)
            {
                Projectile.Kill();
                return;
            }

            // 주인의 화면에서만 판단: 죽었거나 serpent를 들고 있지 않으면 제거
            if (Projectile.owner == Main.myPlayer)
            {
                if (owner.dead || !SerpentForm.IsSerpentItem(owner.HeldItem))
                {
                    Projectile.Kill();
                    return;
                }
            }

            // 계속 살아있게 유지
            Projectile.timeLeft = 2;

            // 타원 궤도 위의 목표 위치 계산 (+ 위아래로 살짝 둥실거림)  ← 동작이 바뀌어도 궤도는 그대로
            Projectile.localAI[0] += OrbitSpeed;
            float t = Projectile.localAI[0];
            Vector2 target = owner.Center + new Vector2(
                (float)Math.Cos(t) * OrbitRadiusX,
                (float)Math.Sin(t) * OrbitRadiusY + OrbitCenterYOffset + (float)Math.Sin(t * 3f) * 4f);

            // 너무 멀어졌으면(순간이동 등) 바로 붙고, 아니면 부드럽게 따라감
            if (Vector2.Distance(Projectile.Center, target) > 1200f)
                Projectile.Center = target;
            else
                Projectile.Center = Vector2.Lerp(Projectile.Center, target, FollowLerp);

            Projectile.velocity = Vector2.Zero;

            // 평소 애니메이션 시간 증가
            Projectile.frameCounter++;

            // 동작 신호가 새로 오면 처음부터 재생, 아니면 동작 시간 증가
            if (Projectile.ai[1] != Projectile.localAI[2])
            {
                Projectile.localAI[2] = Projectile.ai[1];
                Projectile.localAI[1] = 0f;
            }
            else if (Projectile.ai[0] > 0f && Projectile.localAI[1] < 10000f)
            {
                Projectile.localAI[1]++;
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            EnsureLoaded(Mod);

            if (textures == null)
                return false;

            Asset<Texture2D> asset = null;
            SpriteEffects flip = SpriteEffects.None;

            // 동작 중이면 그 동작의 그림, 끝났거나 이미지가 없으면 평소(idle) 그림
            int action = (int)Projectile.ai[0];
            if (action > 0 && action < Sequences.Length && Sequences[action] != null
                && TryGetStep(Sequences[action], (int)Projectile.localAI[1], out Step step))
            {
                asset = textures[action][step.Frame];
                if (step.Flip)
                    flip = SpriteEffects.FlipHorizontally;
            }

            if (asset == null)
            {
                flip = SpriteEffects.None;
                int idleStep = (Projectile.frameCounter / FrameTicks) % IdleOrder.Length;
                asset = textures[ActionIdle][IdleOrder[idleStep]];
            }

            if (asset == null)
                return false;
            Texture2D tex = asset.Value;

            // 이미지마다 크기가 조금씩 달라서, '발끝 가운데'를 기준점으로 맞춰서 떨림을 막음
            Vector2 origin = new Vector2(tex.Width / 2f, tex.Height);
            Vector2 pos = Projectile.Center - Main.screenPosition + new Vector2(0f, DrawFootOffset);

            // 어두운 곳에서도 너무 어두워지지 않게 밝기 보정
            Color color = Color.Lerp(lightColor, Color.White, 0.6f);

            Main.EntitySpriteDraw(tex, pos, null, color, 0f, origin, DrawScale, flip, 0);

            return false; // 기본 그리기는 생략
        }
    }
}