using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using fisola.Content.Hallucination.Boss;

namespace fisola.Content.Hallucination.Sea
{
    // ================================================================
    //  알트린데 (아스모데이우스 다음 보스, 2페이즈): 열정을 광신하는 톱상어
    //   1페이즈: 톱 돌진, 대참격, 용광로, 칼날 날개
    //   2페이즈: 온몸이 달아오름. 동작이 빨라지고 [불기둥]이 더해짐
    // ================================================================
    [AutoloadBossHead]
    public class AltlindeBoss : SeaBoss
    {
        // ===== 조정하기 쉬운 숫자들 =====
        public const int LifeMax = 1800000;
        const int Defense = 95;
        const int ContactDamage = 145;
        protected override int ProjDamage => 80;             // 탄·검 피해 (게임이 난이도에 맞춰 키움)
        protected override int IntroTicks => 130;
        protected override int TransitionTicks => 130;
        protected override int DefeatTicks => 190;
        const float DashDistanceMul = 2f;                    // 돌진 거리 = 경고선이 뜰 때 플레이어와의 거리 × 이 값
        const float DashMin = 1000f, DashMax = 2000f;

        const int Charge = 10, Slash = 11, Furnace = 12, Blades = 13, Eruption = 14;
        protected override int[] Order1 => new[] { Charge, Slash, Furnace, Blades };
        protected override int[] Order2 => new[] { Slash, Charge, Eruption, Blades, Furnace };

        const float ChestDown = 16f;

        public override string Texture => Dir + "Alt_Torso";
        public override string BossHeadTexture => Dir + "AltlindeBoss_Head_Boss";
        protected override string NameKey => "boss.alt";
        protected override string MusicPath => "Content/Hallucination/Sea/Music/" + (phase2 ? "AltlindeBlaze" : "Altlinde");
        protected override int SpareMusic => MusicID.DukeFishron;

        public readonly AltlindeRig Body = new AltlindeRig();
        int face = 1;
        float lean, jaw, wing = 0.5f, heat;

        public Vector2 Chest => NPC.Center + new Vector2(0f, ChestDown);
        float DashSpeed => phase2 ? 42f : 36f;
        int SwingDir => (count % 2 == 0 ? 1 : -1) * face;
        int WindTicks => phase2 ? 27 : 36;
        const int SwingTicks = 14;

        public override void SetDefaults()
        {
            NPC.width = 140;
            NPC.height = 230;
            NPC.HitSound = SoundID.NPCHit4;
            Common(LifeMax, Defense, ContactDamage);
        }

        public override void ModifyNPCLoot(NPCLoot npcLoot) =>
            BossDrops.Add(npcLoot, ModContent.ItemType<AltlindeBag>(), (ModContent.ItemType<PassionTooth>(), SeaLoot.ToothAmount));

        protected override void MarkDowned() => SeaWorld.MarkDowned(true);

        // 몸통에 닿았을 때만 아픔
        public override bool CanHitPlayer(Player target, ref int cooldownSlot)
        {
            if ((int)State <= Defeat || fade < 0.9f)
                return false;
            var core = new Rectangle((int)NPC.Center.X - 48, (int)NPC.Center.Y - 90, 96, 190);
            return target.Hitbox.Intersects(core);
        }

        protected override void Act()
        {
            switch ((int)State)
            {
                case Intro: DoIntro(); break;
                case Transition: DoTransition(); break;
                case Defeat: DoDefeat(); break;
                case Charge: DoCharge(); break;
                case Slash: DoSlash(); break;
                case Furnace: DoFurnace(); break;
                case Blades: DoBlades(); break;
                case Eruption: DoEruption(); break;
                default: Enter(Order1[0]); break;
            }
        }

        int Side => NPC.Center.X < Target.Center.X ? -1 : 1;
        void LookAtTarget() => face = Target.Center.X >= NPC.Center.X ? 1 : -1;

        // ---- 등장: 옆에서 날아들어 검을 겨누고 포효 ----
        void DoIntro()
        {
            LookAtTarget();
            fade = Math.Min(1f, Timer / 40f);
            Steer(Target.Center + new Vector2(Side * 430f, -120f), 20f, 0.07f);
            if (Timer == 60)
            {
                SoundEngine.PlaySound(SoundID.Zombie20 with { Pitch = -0.4f, Volume = 1.3f }, NPC.Center);
                SoundEngine.PlaySound(SoundID.Roar with { Pitch = -0.1f, Volume = 1.2f }, NPC.Center);
                Burst(NPC.Center, DustID.Torch, 70, 16f, 2.4f);
            }
            if (Timer >= IntroTicks)
                Enter(Order1[0]);
        }

        // ---- 온몸이 달아오름 ----
        void DoTransition()
        {
            LookAtTarget();
            if (Timer < 70) Steer(Target.Center + new Vector2(Side * 380f, -140f), 24f, 0.1f);
            else NPC.velocity *= 0.88f;
            if (Timer % 20 == 1 && Timer < 80)
                SoundEngine.PlaySound(SoundID.Item34 with { Pitch = -0.4f + Timer * 0.006f, Volume = 1.2f }, NPC.Center);
            if (!Main.dedServ && Timer < 85)
                for (int i = 0; i < 3; i++)      // 불씨가 가슴으로 빨려 들어감
                {
                    Vector2 off = Main.rand.NextVector2CircularEdge(260f, 260f);
                    Dust d = Dust.NewDustPerfect(Chest + off, DustID.Torch, -off * 0.055f, 0, default, 2.2f);
                    d.noGravity = true;
                }
            if (Timer == 88)
            {
                phase2 = true;
                SoundEngine.PlaySound(SoundID.Item62 with { Pitch = -0.3f, Volume = 1.3f }, NPC.Center);
                SoundEngine.PlaySound(SoundID.Roar with { Pitch = 0.1f, Volume = 1.4f }, NPC.Center);
                Burst(Chest, DustID.Torch, 120, 22f, 3f);
            }
            if (Timer >= TransitionTicks)
                BeginPhase2();
        }

        // ---- 쓰러짐: 검을 내리고 불길이 잦아듦 ----
        void DoDefeat()
        {
            phase2 = true;
            NPC.life = 1;
            if (Timer < 100 && Target.active)
                LookAtTarget();
            if (Timer < 60 && Target.active) Steer(Target.Center + new Vector2(Side * 330f, -90f), 16f, 0.08f);
            else NPC.velocity *= 0.93f;
            if (Timer > 120)
                fade = Math.Max(0f, 1f - (Timer - 120) / (DefeatTicks - 125f));
            if (Timer == 1)
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.7f, Volume = 1.1f }, NPC.Center);
            if (!Main.dedServ && Timer % 3 == 0)
            {
                Dust d = Dust.NewDustPerfect(Chest + Main.rand.NextVector2Circular(80f, 120f), Timer < 90 ? DustID.Torch : DustID.GoldFlame, new Vector2(0f, -Main.rand.NextFloat(1f, 4f)), 0, default, 1.8f);
                d.noGravity = true;
            }
            if (Timer >= DefeatTicks)
                Finish();
        }

        // ---- 톱 돌진: 경고선 → 검과 주둥이를 앞세워 지나감 ----
        void DoCharge()
        {
            int total = phase2 ? 4 : 3;
            switch ((int)Step)
            {
                case 0:     // 옆으로 비켜서며 겨눔
                    if (CheckTransition()) return;
                    LookAtTarget();
                    Steer(Target.Center + new Vector2(Side * 600f, count % 2 == 0 ? -150f : 90f), 26f, 0.12f);
                    if (Timer >= (count == 0 ? 50 : phase2 ? 18 : 26))
                    {
                        aim = (Target.Center - NPC.Center).ToRotation();
                        spot = new Vector2(MathHelper.Clamp(Vector2.Distance(Target.Center, NPC.Center) * DashDistanceMul, DashMin, DashMax), 0f);
                        Shoot<AltWarn>(Chest, Vector2.Zero, aim, spot.X + 260f, phase2 ? 26f : 34f);
                        SoundEngine.PlaySound(SoundID.Item15 with { Pitch = 0.2f, Volume = 0.9f }, NPC.Center);
                        NextStep(1);
                    }
                    break;
                case 1:     // 경고선
                    face = Math.Cos(aim) >= 0 ? 1 : -1;
                    NPC.velocity = Vector2.Lerp(NPC.velocity, -aim.ToRotationVector2() * 3f, 0.15f);
                    if (Timer >= (phase2 ? 26 : 34))
                    {
                        SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.1f, Volume = 1.2f }, NPC.Center);
                        SoundEngine.PlaySound(SoundID.Item22 with { Pitch = -0.2f, Volume = 1.2f }, NPC.Center);
                        Shoot<AltSword>(Chest, Vector2.Zero, NPC.whoAmI, spot.X / DashSpeed, 0f, 1.25f);
                        NextStep(2);
                    }
                    break;
                case 2:     // 돌진. 지나간 자리에 불씨가 양옆으로 퍼짐
                    NPC.velocity = aim.ToRotationVector2() * DashSpeed;
                    if (Timer % (phase2 ? 4 : 6) == 0)
                    {
                        Vector2 n = (aim + MathHelper.PiOver2).ToRotationVector2();
                        float s = (int)Timer % 8 == 0 ? 1f : -1f;
                        Shoot<AltFlame>(NPC.Center, n * s * 3.2f, 1f, 0f, 0f, 0.8f);
                    }
                    if (Timer >= spot.X / DashSpeed)
                        NextStep(3);
                    break;
                default:    // 멈춤
                    NPC.velocity *= 0.84f;
                    if (Timer >= 14)
                    {
                        count++;
                        if (count >= total) NextAttack();
                        else NextStep(0);
                    }
                    break;
            }
        }

        // ---- 대참격: 다가와서 크게 베고, 불의 검기를 날림 ----
        void DoSlash()
        {
            int total = phase2 ? 4 : 3;
            switch ((int)Step)
            {
                case 0:
                    if (CheckTransition()) return;
                    LookAtTarget();
                    Steer(Target.Center + new Vector2(Side * 330f, -40f), 28f, 0.14f);
                    if (Timer >= (count == 0 ? 48 : phase2 ? 14 : 22))
                    {
                        aim = (Target.Center - NPC.Center).ToRotation();
                        SoundEngine.PlaySound(SoundID.Item22 with { Pitch = 0.3f, Volume = 1f }, NPC.Center);
                        Shoot<AltArc>(Chest, Vector2.Zero, NPC.whoAmI, aim, WindTicks);
                        NextStep(1);
                    }
                    break;
                case 1:     // 검을 뒤로 젖힘
                    NPC.velocity *= 0.86f;
                    if (Timer >= WindTicks)
                    {
                        SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.4f, Volume = 1.3f }, NPC.Center);
                        Shoot<AltSword>(Chest, Vector2.Zero, NPC.whoAmI, SwingTicks + 2, 0f, 1.35f);
                        NextStep(2);
                    }
                    break;
                case 2:     // 휘두름
                    NPC.velocity = aim.ToRotationVector2() * (Timer < 9 ? 21f : 9f);
                    if (Timer == 7)
                    {
                        Vector2 dir = aim.ToRotationVector2();
                        Shoot<AltWave>(Chest + dir * 170f, dir * 15f);
                        if (phase2)
                            for (int s = -1; s <= 1; s += 2)
                                Shoot<AltWave>(Chest + dir.RotatedBy(s * 0.45f) * 150f, dir.RotatedBy(s * 0.45f) * 13f);
                    }
                    if (Timer >= SwingTicks)
                        NextStep(3);
                    break;
                default:
                    NPC.velocity *= 0.85f;
                    if (Timer >= 14)
                    {
                        count++;
                        if (count >= total) NextAttack();
                        else NextStep(0);
                    }
                    break;
            }
        }

        // ---- 용광로: 가슴의 입이 열리고 불덩이가 소용돌이로 뿜어져 나옴 ----
        void DoFurnace()
        {
            if (CheckTransition()) return;
            LookAtTarget();
            Steer(Target.Center + new Vector2(Side * 420f, -250f), Timer < 60 ? 20f : 4.5f, 0.08f);
            const int Start = 65, Last = 285;
            if (Timer == Start - 25)
                SoundEngine.PlaySound(SoundID.Item34 with { Pitch = -0.6f, Volume = 1.3f }, Chest);
            if (Timer >= Start && Timer <= Last)
            {
                int step = phase2 ? 7 : 8;
                if (Timer % step == 0)
                {
                    int n = (int)(Timer - Start) / step, arms = phase2 ? 4 : 3;
                    float a = n * 0.19f * (Cycle % 2 == 0 ? 1f : -1f);
                    if (n % 3 == 0)
                        SoundEngine.PlaySound(SoundID.Item20 with { Pitch = -0.3f, Volume = 0.8f }, Chest);
                    for (int i = 0; i < arms; i++)
                        Shoot<AltFlame>(Chest, (a + MathHelper.TwoPi * i / arms).ToRotationVector2() * 7f);
                }
                if ((Timer - Start) % 70 == 45)
                {
                    SoundEngine.PlaySound(SoundID.Item45 with { Pitch = -0.2f }, Chest);
                    Vector2 dir = (Target.Center - Chest).SafeNormalize(Vector2.UnitY);
                    for (int i = -2; i <= 2; i++)
                        Shoot<AltFlame>(Chest, dir.RotatedBy(i * 0.17f) * 10.5f);
                }
            }
            if (Timer >= Last + 45)
                NextAttack();
        }

        // ---- 칼날 날개: 날개의 칼날이 떨어져 나가 플레이어를 둘러싸고 차례로 내리꽂힘 ----
        void DoBlades()
        {
            if (CheckTransition()) return;
            LookAtTarget();
            Steer(Target.Center + new Vector2(Side * 520f, -230f), 13f);
            if (Timer == 45)
            {
                SoundEngine.PlaySound(SoundID.Item101 with { Pitch = -0.2f, Volume = 1.2f }, NPC.Center);
                aim = Server ? Main.rand.NextFloat(MathHelper.TwoPi) : aim;
                NPC.netUpdate = true;
                for (int i = 0; i < AltlindeRig.Blades * 2; i++)
                    Shoot<AltBlade>(Chest + new Vector2(i < AltlindeRig.Blades ? -60f : 60f, -40f), Vector2.Zero, i + (phase2 ? 100 : 0), NPC.whoAmI, aim);
            }
            if (Timer >= 45 + AltBlade.LifeFor(AltlindeRig.Blades * 2 - 1, phase2) + 15)
                NextAttack();
        }

        // ---- 불기둥 (2페이즈): 줄지어 솟는 불기둥. 다음 줄은 앞 줄의 사이에서 솟음 ----
        void DoEruption()
        {
            LookAtTarget();
            Steer(Target.Center + new Vector2(Side * 460f, -280f), 12f);
            const int Gap = 62, Volleys = 4;
            if (Timer >= 45 && count < Volleys && (Timer - 45) % Gap == 0)
            {
                const float Space = 270f;
                float x = count % 2 == 0 ? Target.Center.X : Target.Center.X + Space / 2f;
                if (count % 2 == 1 && spot.X != 0f)
                    x = spot.X + Space / 2f;
                spot = new Vector2(x, 0f);
                for (int i = -4; i <= 4; i++)
                    Shoot<AltPillar>(new Vector2(x + i * Space, Target.Center.Y), Vector2.Zero, 0f, 0f, 0f, 1.1f);
                count++;
            }
            if (Timer >= 45 + Gap * Volleys + 50)
                NextAttack();
        }

        // ================= 자세 =================
        protected override void Pose()
        {
            float t = Main.GameUpdateCount;
            Vector2 look = Target.active ? Target.Center - (NPC.Center + new Vector2(0f, -70f)) : new Vector2(face, 0f);
            float toTarget = look.ToRotation();
            float headRot = MathHelper.Clamp(MathHelper.WrapAngle(face > 0 ? toTarget : toTarget - MathHelper.Pi), -0.55f, 0.55f);
            float wantLean = MathHelper.Clamp(NPC.velocity.X * 0.012f, -0.35f, 0.35f);
            float bob = (float)Math.Sin(t * 0.05f) * 8f;
            // 평소: 검을 앞으로 비스듬히 들고, 다른 손은 발톱을 세움
            Vector2 sword = new Vector2(face * 176f, 34f + bob), claw = new Vector2(-face * 150f, 30f - bob);
            float swordRot = face > 0 ? -0.75f : MathHelper.Pi + 0.75f, stiff = 0.16f;
            float wantJaw = 0.12f, wantWing = 0.55f, wantHeat = phase2 ? 0.45f + 0.15f * (float)Math.Sin(t * 0.13f) : 0f;

            switch ((int)State)
            {
                case Intro:
                    if (Timer > 55) { wantJaw = 1f; wantWing = 1f; swordRot = toTarget; sword = new Vector2(face * 170f, -30f); }
                    break;
                case Transition:
                    wantJaw = Timer > 86 ? 1f : 0.2f; wantWing = Timer > 86 ? 1f : 0f; wantHeat = Timer > 86 ? 1f : Timer / 86f;
                    sword = new Vector2(face * 150f, 60f); claw = new Vector2(-face * 170f, -20f);
                    headRot = -0.4f * face; swordRot = MathHelper.PiOver2 - face * 0.5f;
                    if (Timer > 86) swordRot = -MathHelper.PiOver2 + face * 0.5f;
                    break;
                case Defeat:
                    wantJaw = 0f; wantWing = 0.15f; wantHeat = 0f; headRot = 0.35f * face;
                    sword = new Vector2(face * 120f, 96f); claw = new Vector2(-face * 90f, 84f); swordRot = MathHelper.PiOver2 - face * 0.25f; stiff = 0.05f;
                    break;
                case Charge when Step == 1 || Step == 2:
                    headRot = MathHelper.WrapAngle(face > 0 ? aim : aim - MathHelper.Pi);
                    wantLean = face * (Step == 1 ? 0.45f : 1.0f) + headRot * 0.5f;
                    sword = Step == 1 ? aim.ToRotationVector2() * 60f + new Vector2(face * 40f, 0f) : aim.ToRotationVector2() * 190f;
                    claw = -aim.ToRotationVector2() * 130f; swordRot = aim; stiff = 0.35f; wantWing = Step == 1 ? 0.9f : 0f; wantJaw = Step == 1 ? 0.8f : 0.3f;
                    break;
                case Slash when Step == 1 || Step == 2:
                {
                    float from = aim - SwingDir * 2.1f, to = aim + SwingDir * 1.35f;
                    float k = Step == 1 ? 0f : MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(Timer / SwingTicks, 0f, 1f));
                    swordRot = MathHelper.Lerp(from, to, k);
                    sword = AltlindeRig.Dir(swordRot) * 95f + new Vector2(face * 84f, -20f);
                    stiff = Step == 1 ? 0.2f : 0.8f; wantJaw = 0.8f; wantWing = 0.9f;
                    wantLean = Step == 1 ? -face * 0.2f : face * 0.35f;
                    break;
                }
                case Slash when Step == 3:
                    swordRot = aim + SwingDir * 1.35f; sword = AltlindeRig.Dir(swordRot) * 90f + new Vector2(face * 84f, -20f);
                    break;
                case Furnace:
                    wantHeat = Math.Max(wantHeat, Timer > 40 ? 0.85f : 0.3f); wantWing = 1f; wantJaw = 0.7f;
                    sword = new Vector2(face * 190f, 40f); claw = new Vector2(-face * 180f, 20f); swordRot = MathHelper.PiOver2 - face * 0.9f;
                    break;
                case Blades:
                    wantWing = 1f; wantJaw = 0.6f; swordRot = toTarget; sword = new Vector2(face * 172f, -10f);
                    break;
                case Eruption:
                    wantWing = 0.9f; wantJaw = 0.7f; swordRot = MathHelper.PiOver2; sword = new Vector2(face * 165f, 10f + ((Timer - 45) % 62 < 12 ? 60f : -30f)); stiff = 0.3f;
                    break;
            }
            lean = MathHelper.Lerp(lean, wantLean, 0.16f);
            jaw = MathHelper.Lerp(jaw, wantJaw, 0.14f);
            wing = MathHelper.Lerp(wing, wantWing, 0.09f);
            heat = MathHelper.Lerp(heat, wantHeat, 0.08f);
            Body.Update(Chest + NPC.velocity, NPC.velocity, face, lean, sword, claw, swordRot, headRot, t, stiff);
            Lighting.AddLight(Chest, 1.2f * fade, 0.55f * fade, 0.25f * fade);
            if (phase2 && !Fading && Main.rand.NextBool(3))
            {
                Dust d = Dust.NewDustPerfect(Chest + Main.rand.NextVector2Circular(110f, 120f), DustID.Torch, new Vector2(0f, -3f), 0, default, 1.6f);
                d.noGravity = true;
            }
        }

        bool ChestOpen => (int)State == Furnace && Timer > 40 || (int)State == Transition && phase2 || phase2 && !Fading && (int)State != Defeat;

        protected override Rig Assemble()
        {
            int gone = 0;
            int type = ModContent.ProjectileType<AltBlade>();
            foreach (Projectile p in Main.ActiveProjectiles)
                if (p.type == type)
                    gone++;
            Body.Build(Chest, face, lean, jaw, wing, ChestOpen, (int)(Main.GameUpdateCount / 3 % 2), Main.GameUpdateCount, Math.Max(0f, heat), true, Math.Min(gone, AltlindeRig.Blades * 2));
            return Body;
        }

        // 돌진하는 동안 불꽃 잔상
        protected override void DrawBehind(SpriteBatch sb, Rig rig, Vector2 screenPos, Color drawColor)
        {
            if ((int)State != Charge || Step != 2)
                return;
            for (int i = 3; i >= 1; i--)
                DrawRig(sb, rig, screenPos, drawColor, 0.16f / i * fade, -NPC.velocity * i * 1.3f, true, new Color(255, 110, 50));
        }
    }
}
