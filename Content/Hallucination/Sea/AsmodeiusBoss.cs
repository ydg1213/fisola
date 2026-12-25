using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using fisola.Content.Hallucination.Boss;

namespace fisola.Content.Hallucination.Sea
{
    // ================================================================
    //  아스모데이우스 (우로보로스 다음 보스, 2페이즈): 나아가려는 마음을 꺾으려는 해파리
    //   1페이즈: 눈물비, 촉수 창, 해파리 떼, 가시관
    //   2페이즈: 갓에 금이 가고 눈이 모두 뜨임. 공격이 더 촘촘해지고 [좁혀지는 시선]이 더해짐
    //   NPC 자리는 몸 전체의 한가운데이고, 심장은 그보다 HeartDown만큼 아래에 있습니다.
    // ================================================================
    [AutoloadBossHead]
    [LegacyName("AsmodeusBoss")]   // 예전 이름 (저장된 기록을 알아보기 위함)
    public class AsmodeiusBoss : SeaBoss
    {
        // ===== 조정하기 쉬운 숫자들 =====
        public const int LifeMax = 1500000;
        const int Defense = 85;
        const int ContactDamage = 130;
        protected override int ProjDamage => 74;             // 탄 피해 (게임이 난이도에 맞춰 키움)
        protected override int IntroTicks => 170;
        protected override int TransitionTicks => 150;
        protected override int DefeatTicks => 170;

        const int Weep = 10, Sting = 11, Brood = 12, Crown = 13, Gaze = 14;
        protected override int[] Order1 => new[] { Weep, Sting, Brood, Crown };
        protected override int[] Order2 => new[] { Sting, Gaze, Weep, Crown, Brood };

        const float HeartDown = 74f;

        public override string Texture => Dir + "Asmo_Body";
        public override string BossHeadTexture => Dir + "AsmodeiusBoss_Head_Boss";
        protected override string NameKey => "boss.asmo";
        protected override string MusicPath => "Content/Hallucination/Sea/Music/" + (phase2 ? "AsmodeiusBroken" : "Asmodeius");
        protected override int SpareMusic => MusicID.EmpressOfLight;

        readonly AsmodeiusRig rig = new AsmodeiusRig();
        readonly Vector2[] hands = new Vector2[4];
        float pulse, heartGlow, halo = 1f;
        int eyes;

        public Vector2 Heart => NPC.Center + new Vector2(0f, HeartDown);

        public override void SetDefaults()
        {
            NPC.width = 220;
            NPC.height = 290;
            NPC.HitSound = SoundID.NPCHit13;
            Common(LifeMax, Defense, ContactDamage);
        }

        public override void ModifyNPCLoot(NPCLoot npcLoot) =>
            BossDrops.Add(npcLoot, ModContent.ItemType<AsmodeiusBag>(), (ModContent.ItemType<DespairTear>(), SeaLoot.TearAmount));

        protected override void MarkDowned() => SeaWorld.MarkDowned(false);

        // 몸통과 갓의 안쪽에 닿았을 때만 아픔 (흔들리는 촉수는 아프지 않음)
        public override bool CanHitPlayer(Player target, ref int cooldownSlot)
        {
            if ((int)State <= Defeat || fade < 0.9f)
                return false;
            var core = new Rectangle((int)NPC.Center.X - 42, (int)NPC.Center.Y - 20, 84, 150);
            var bell = new Rectangle((int)NPC.Center.X - 105, (int)NPC.Center.Y - 125, 210, 95);
            return target.Hitbox.Intersects(core) || target.Hitbox.Intersects(bell);
        }

        protected override void Act()
        {
            switch ((int)State)
            {
                case Intro: DoIntro(); break;
                case Transition: DoTransition(); break;
                case Defeat: DoDefeat(); break;
                case Weep: DoWeep(); break;
                case Sting: DoSting(); break;
                case Brood: DoBrood(); break;
                case Crown: DoCrown(); break;
                case Gaze: DoGaze(); break;
                default: Enter(Order1[0]); break;
            }
        }

        // ---- 등장: 눈을 감은 채 가라앉듯 내려와서 눈을 뜸 ----
        void DoIntro()
        {
            fade = Math.Min(1f, Timer / 90f);
            Steer(Target.Center + new Vector2(0f, -250f), 9f, 0.05f);
            if (Timer == 1)
                SoundEngine.PlaySound(SoundID.Zombie105 with { Pitch = -0.8f, Volume = 0.9f }, NPC.Center);
            if (Timer == IntroTicks - 40)
            {
                SoundEngine.PlaySound(SoundID.Roar with { Pitch = -0.7f, Volume = 1.2f }, NPC.Center);
                Burst(NPC.Center, DustID.PurpleTorch, 60, 14f, 2f);
            }
            if (Timer >= IntroTicks)
                Enter(Order1[0]);
        }

        // ---- 갓에 금이 가고 눈이 모두 뜨임 ----
        void DoTransition()
        {
            if (Timer < 80) Steer(Target.Center + new Vector2(NPC.Center.X < Target.Center.X ? -300f : 300f, -190f), 16f, 0.07f);
            else NPC.velocity *= 0.9f;
            if (Timer == 1 || Timer == 45 || Timer == 80)
            {
                SoundEngine.PlaySound(SoundID.Item27 with { Pitch = -0.6f + Timer * 0.004f, Volume = 1.3f }, NPC.Center);
                Burst(NPC.Center + new Vector2(0f, -110f), DustID.PinkTorch, 30, 9f, 1.8f);
            }
            if (Timer == 105)
            {
                phase2 = true;
                SoundEngine.PlaySound(SoundID.Roar with { Pitch = -0.4f, Volume = 1.4f }, NPC.Center);
                Burst(NPC.Center + new Vector2(0f, -90f), DustID.PurpleTorch, 90, 18f, 2.4f);
            }
            if (Timer >= TransitionTicks)
                BeginPhase2();
        }

        // ---- 쓰러짐: 눈을 하나씩 감고, 심장의 빛이 꺼지며 사라짐 ----
        void DoDefeat()
        {
            phase2 = true;
            NPC.life = 1;
            if (Timer < 50 && Target.active) Steer(Target.Center + new Vector2(NPC.Center.X < Target.Center.X ? -280f : 280f, -170f), 13f, 0.07f);
            else NPC.velocity = Vector2.Lerp(NPC.velocity, new Vector2(0f, 0.9f), 0.06f);
            if (Timer > 90)
                fade = Math.Max(0f, 1f - (Timer - 90) / (DefeatTicks - 95f));
            if (Timer == 1)
                SoundEngine.PlaySound(SoundID.NPCDeath62 with { Pitch = -0.6f, Volume = 1.2f }, NPC.Center);
            if (!Main.dedServ && Timer % 3 == 0)
            {
                Dust d = Dust.NewDustPerfect(NPC.Center + Main.rand.NextVector2Circular(130f, 170f), DustID.PurpleTorch, new Vector2(0f, -Main.rand.NextFloat(1f, 4f)), 0, default, 1.8f);
                d.noGravity = true;
            }
            if (Timer >= DefeatTicks)
                Finish();
        }

        // ---- 눈물비: 줄지어 떨어지는 눈물. 줄마다 반 칸씩 어긋나므로 사이로 지나갈 수 있음 ----
        void DoWeep()
        {
            if (CheckTransition()) return;
            Steer(Target.Center + new Vector2((float)Math.Sin(Timer * 0.022f) * 430f, -262f), 13f);
            int row = phase2 ? 40 : 50;
            int last = 45 + row * 5;
            if (Timer >= 45 && Timer <= last && (Timer - 45) % row == 0)
            {
                int n = (int)(Timer - 45) / row;
                SoundEngine.PlaySound(SoundID.Item21 with { Pitch = -0.5f }, NPC.Center);
                const float Gap = 165f;
                float slant = phase2 ? (n % 2 == 0 ? 2.6f : -2.6f) : 0f;
                float baseX = (float)Math.Floor(Target.Center.X / Gap) * Gap + (n % 2) * Gap * 0.5f;
                for (int i = -6; i <= 6; i++)
                    Shoot<AsmoTear>(new Vector2(baseX + i * Gap - slant * 78f, Math.Max(60f, Target.Center.Y - 700f)), new Vector2(slant, 8.5f));
            }
            // 눈에서 떨어지는, 플레이어를 겨눈 눈물
            if (Timer >= 70 && Timer <= last && Timer % (phase2 ? 34 : 44) == 0)
            {
                Vector2 from = NPC.Center + new Vector2((int)(Timer / 34) % 2 == 0 ? -58f : 58f, -HeartDown + 18f);
                Shoot<AsmoTear>(from, (Target.Center - from).SafeNormalize(Vector2.UnitY) * 8f);
            }
            if (Timer >= last + 70)
                NextAttack();
        }

        // ---- 촉수 창: 경고선을 따라 촉수가 찔러 들어옴 ----
        void DoSting()
        {
            if (CheckTransition()) return;
            Steer(Target.Center + new Vector2(NPC.Center.X < Target.Center.X ? -440f : 440f, -235f), 14f);
            int gap = phase2 ? 56 : 68, volleys = phase2 ? 5 : 4;
            if (Timer >= 50 && count < volleys && (Timer - 50) % gap == 0)
            {
                SoundEngine.PlaySound(SoundID.Item15 with { Pitch = -0.7f, Volume = 0.8f }, Target.Center);
                if (Server)
                {
                    float a = Main.rand.NextFloat(MathHelper.TwoPi);
                    int warn = phase2 ? 40 : 48;
                    if (count % 2 == 0)      // 한 점에서 만나는 다섯 갈래
                        for (int i = 0; i < 5; i++)
                            Lance(Target.Center, a + MathHelper.TwoPi * i / 5f, warn);
                    else                     // 나란한 세 줄 + 2페이즈에는 가로지르는 두 줄
                    {
                        Vector2 n = (a + MathHelper.PiOver2).ToRotationVector2();
                        for (int i = -1; i <= 1; i++)
                            Lance(Target.Center + n * i * 175f, a, warn);
                        if (phase2)
                            for (int i = -1; i <= 1; i += 2)
                                Lance(Target.Center + a.ToRotationVector2() * i * 150f, a + MathHelper.PiOver2, warn + 14);
                    }
                }
                count++;
            }
            if (Timer >= 50 + gap * volleys + 50)
                NextAttack();
        }

        void Lance(Vector2 through, float angle, int warn) =>
            Shoot<AsmoLance>(through - angle.ToRotationVector2() * 640f, Vector2.Zero, angle, warn);

        // ---- 해파리 떼: 다가와서 잠시 뒤 터지는 작은 해파리 ----
        void DoBrood()
        {
            if (CheckTransition()) return;
            Steer(Target.Center + new Vector2((float)Math.Cos(Timer * 0.014f) * 430f, -262f), 10f);
            int amount = phase2 ? 8 : 6;
            if (Timer >= 40 && count < amount && (Timer - 40) % 14 == 0)
            {
                SoundEngine.PlaySound(SoundID.Item87 with { Pitch = 0.2f, Volume = 0.7f }, NPC.Center);
                float a = MathHelper.Pi * (0.12f + 0.76f * count / (amount - 1f));
                Shoot<AsmoJelly>(NPC.Center + new Vector2(0f, -10f), a.ToRotationVector2() * 11f, count, amount, phase2 ? 1f : 0f);
                count++;
            }
            if (Timer >= 40 + amount * 14 + 215)
                NextAttack();
        }

        // ---- 가시관: 머리 위의 고리가 플레이어를 둘러싸고 좁아짐 ----
        void DoCrown()
        {
            if (CheckTransition()) return;
            Steer((Timer < 80 ? Target.Center : spot) + new Vector2(0f, -400f), 15f);
            if (Timer < 80)
                spot = Target.Center;
            if (Timer == 30)
            {
                SoundEngine.PlaySound(SoundID.Item29 with { Pitch = -0.8f, Volume = 1.1f }, NPC.Center);
                Shoot<AsmoCrown>(Target.Center, Vector2.Zero, NPC.target, phase2 ? 1f : 0f);
            }
            int step = phase2 ? 34 : 42;
            if (Timer >= 130 && Timer <= 340 && Timer % step == 0)
            {
                SoundEngine.PlaySound(SoundID.Item21 with { Pitch = -0.2f, Volume = 0.8f }, NPC.Center);
                Vector2 from = NPC.Center + new Vector2(0f, -30f);
                Vector2 dir = (Target.Center - from).SafeNormalize(Vector2.UnitY);
                int half = phase2 ? 2 : 1;
                for (int i = -half; i <= half; i++)
                    Shoot<AsmoTear>(from, dir.RotatedBy(i * 0.30f) * 7f);
            }
            if (Timer >= AsmoCrown.Total + 40)
                NextAttack();
        }

        // ---- 좁혀지는 시선 (2페이즈): 두 눈의 빛이 양옆에서 좁혀 오고, 그 사이로 눈물이 떨어짐 ----
        void DoGaze()
        {
            const int Aim = 60;
            if (Timer < Aim)
                Steer(Target.Center + new Vector2(0f, -300f), 17f, 0.1f);
            else
                NPC.velocity *= 0.85f;
            if (Timer == Aim)
            {
                aim = (Target.Center - NPC.Center).ToRotation();
                NPC.netUpdate = true;
                for (int s = -1; s <= 1; s += 2)
                    Shoot<AsmoGaze>(NPC.Center, Vector2.Zero, NPC.whoAmI, s, aim, 1.25f);
            }
            int start = Aim + AsmoGaze.Warn + AsmoGaze.Close;
            if (Timer >= start - 30 && Timer <= start + AsmoGaze.Hold - 20 && Timer % 26 == 0)
            {
                float side = (int)(Timer / 26) % 2 == 0 ? 0.13f : -0.13f;
                Shoot<AsmoTear>(NPC.Center, (aim + side).ToRotationVector2() * 8.5f);
            }
            if (Timer >= Aim + AsmoGaze.Total + 25)
                NextAttack();
        }

        // ================= 자세 =================
        protected override void Pose()
        {
            float t = Main.GameUpdateCount;
            float sway = (float)Math.Sin(t * 0.04f) * 10f;
            // 0 왼쪽 위, 1 왼쪽 아래, 2 오른쪽 위, 3 오른쪽 아래 (심장 기준)
            Vector2 up = new Vector2(152f, -62f + sway), low = new Vector2(118f, 56f - sway);
            bool hookUp = false, hookLow = false;
            float wantPulse = 0.5f + 0.5f * (float)Math.Sin(t * 0.07f), wantGlow = 0.15f, wantHalo = 1f, spin = 0.005f;
            int act = (int)State;
            eyes = phase2 ? 3 : 2;
            switch (act)
            {
                case Intro:
                    // 가슴 앞에 손을 모았다가 펼침
                    if (Timer < IntroTicks - 40) { up = new Vector2(30f, -8f); low = new Vector2(34f, 30f); hookUp = hookLow = true; eyes = 0; }
                    else eyes = Timer < IntroTicks - 32 ? 1 : 2;
                    break;
                case Transition:
                    up = new Vector2(70f, -96f); low = new Vector2(60f, 10f); hookUp = hookLow = true; wantGlow = 1f; spin = 0.03f;
                    if (phase2) { up = new Vector2(150f, -110f); low = new Vector2(150f, 40f); hookUp = hookLow = false; }
                    else eyes = Timer % 24 < 12 ? 1 : 2;
                    break;
                case Defeat:
                    up = new Vector2(66f, 70f); low = new Vector2(40f, 92f); wantGlow = 0f; spin = 0.001f; wantHalo = 0.4f;
                    eyes = Timer < 50 ? 3 : Timer < 75 ? 1 : 0;
                    break;
                case Weep: up = new Vector2(132f, -118f + sway); low = new Vector2(150f, 8f); break;
                case Sting: up = new Vector2(120f, -30f); low = new Vector2(104f, 70f); hookUp = hookLow = true; if ((Timer - 50) % (phase2 ? 56 : 68) > 40) { up = new Vector2(168f, -20f); low = new Vector2(150f, 50f); } break;
                case Brood: up = new Vector2(96f, 0f); low = new Vector2(70f, 66f); wantPulse = (Timer - 40) % 14 < 7 ? 1f : -0.6f; break;
                case Crown: up = new Vector2(118f, -122f); low = new Vector2(112f, -40f); wantHalo = Timer > 25 && Timer < AsmoCrown.Total ? 0f : 1f; break;
                case Gaze: up = new Vector2(172f, -40f); low = new Vector2(150f, 30f); wantGlow = 0.8f; spin = 0.02f; break;
            }
            hands[0] = new Vector2(-up.X, up.Y); hands[2] = up;
            hands[1] = new Vector2(-low.X, low.Y); hands[3] = low;
            rig.Hook[0] = rig.Hook[2] = hookUp;
            rig.Hook[1] = rig.Hook[3] = hookLow;
            pulse = MathHelper.Lerp(pulse, wantPulse, 0.15f);
            heartGlow = MathHelper.Lerp(heartGlow, wantGlow + 0.15f * (float)Math.Sin(t * 0.12f), 0.1f);
            halo = MathHelper.Lerp(halo, wantHalo, 0.08f);
            rig.Update(Heart + NPC.velocity, NPC.velocity, hands, t, spin);
            Lighting.AddLight(Heart, 0.9f * fade, 0.5f * fade, 0.6f * fade);
            Lighting.AddLight(NPC.Center + new Vector2(0f, -90f), 0.6f * fade, 0.4f * fade, 0.9f * fade);
        }

        protected override Rig Assemble()
        {
            rig.Build(Heart, MathHelper.Clamp(NPC.velocity.X * -0.006f, -0.12f, 0.12f), eyes, phase2, pulse, Math.Max(0f, heartGlow), halo);
            return rig;
        }

        // 갓의 큰 눈 자리 (좁혀지는 시선이 나오는 곳). side -1 왼쪽, 1 오른쪽
        public Vector2 GazeEye(int side) => NPC.Center + new Vector2(side * 58f, HeartDown - AsmodeiusRig.BellUp - 74f);
    }
}
