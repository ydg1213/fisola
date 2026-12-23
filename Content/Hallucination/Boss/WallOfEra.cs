using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;
using fisola.Content.Locale;

namespace fisola.Content.Hallucination.Boss
{
    // ================================================================
    //  시대의 벽 (문로드 이후 보스, 3페이즈)
    //   1페이즈 (체력 100~66%): 날개, 깃털 부채꼴, 경고선 뒤 레이저
    //   2페이즈 (66~33%): 팔이 돋아남. 손바닥 불덩이, 총 연사, 칼 휘두르기 돌진
    //   3페이즈 (33~0%): 무너진 몸. 오각형 신경망 레이저, 조준 신경망 레이저
    //   페이즈가 넘어갈 때 잠깐 무적이 되며 몸이 무너지는 그림으로 바뀝니다.
    //   쓰러뜨리면 할루의 결말 대화(선택지)가 시작됩니다. (HalluEnding.cs)
    // ================================================================
    public class WallOfEra : ModNPC
    {
        const string Dir = "fisola/Content/Hallucination/Boss/";
        public override string Texture => Dir + "WallBody1";

        // ===== 조정하기 쉬운 숫자들 =====
        public const int LifeMax = 960000;
        const float LifePerExtraPlayer = 0.2f;    // 멀티: 소환할 때 접속해 있던 사람이 한 명 늘 때마다 체력 +20% (2명 1.2배, 3명 1.4배, 4명 1.6배)
        const int Defense = 90;
        const int ContactDamage = 120;
        public const int ProjDamage = 70;         // 레이저·칼 피해 (게임이 난이도에 맞춰 키움). 깃털·총알·불은 아래 비율로 줄임
        const float FeatherDamage = 0.6f, BulletDamage = 0.5f, FireDamage = 0.75f;
        const float Phase2At = 0.66f, Phase3At = 0.33f;
        const int TransitionTicks = 120;          // 페이즈 전환 연출 (무적)
        const float HoverSpeed = 16f;
        const float KeepAway = 420f;              // 플레이어와 이보다 가까워지면 밀려나듯 물러남
        const float Phase2Late = 0.495f;          // 2페이즈 절반(66%와 33%의 가운데) 아래부터 돌진 패턴이 끼어듦
        const int DashWarnTicks = 45;             // 돌진 전 경고선 시간 (60 = 1초)
        const float DashSpeed = 34f;
        const float DashDistanceMul = 2f;         // 돌진 거리 = 경고선이 뜰 때 플레이어와의 직선 거리 × 이 값
        const int DashMaxTicks = 150;             // 돌진이 이보다 길어지면 멈춤 (안전장치)

        // 배경음악: 1·2페이즈는 신성한 오케스트라, 3페이즈는 무너진 뒤의 곡
        const string MusicHoly = "Content/Hallucination/Boss/Music/WallOfEraHoly";
        const string MusicCollapse = "Content/Hallucination/Boss/Music/WallOfEraCollapse";

        // ai[0] 페이즈, ai[1] 공격 번호, ai[2] 공격 타이머, ai[3] 공격 순서 카운터
        int Phase { get => (int)NPC.ai[0]; set => NPC.ai[0] = value; }
        int Attack { get => (int)NPC.ai[1]; set => NPC.ai[1] = value; }
        ref float Timer => ref NPC.ai[2];
        ref float Cycle => ref NPC.ai[3];
        ref float Transition => ref NPC.localAI[0];
        float swayOffset;

        static Asset<Texture2D> body2, body3, wings, armHang, armRaise, armSwipe, armPalm, sword, gun;

        public override void Load()
        {
            if (Main.dedServ) return;
            body2 = Req("WallBody2"); body3 = Req("WallBody3"); wings = Req("WallWings");
            armHang = Req("WallArmHang"); armRaise = Req("WallArmRaise"); armSwipe = Req("WallArmSwipe"); armPalm = Req("WallArmPalm");
            sword = Req("WallSword"); gun = Req("WallGun");
        }

        static Asset<Texture2D> Req(string n) => ModContent.Request<Texture2D>(Dir + n);

        public override void Unload()
        {
            body2 = body3 = wings = armHang = armRaise = armSwipe = armPalm = sword = gun = null;
        }

        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[Type] = 1;
            NPCID.Sets.MPAllowedEnemies[Type] = true;
            NPCID.Sets.BossBestiaryPriority.Add(Type);
            NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, new NPCID.Sets.NPCBestiaryDrawModifiers() { Hide = true });
            foreach (int buff in new[] { BuffID.Confused, BuffID.Poisoned, BuffID.OnFire, BuffID.Frostburn, BuffID.CursedInferno, BuffID.Ichor, BuffID.Venom })
                NPCID.Sets.SpecificDebuffImmunity[Type][buff] = true;
        }

        public override void SetDefaults()
        {
            NPC.width = 180;
            NPC.height = 180;
            NPC.damage = ContactDamage;
            NPC.defense = Defense;
            NPC.lifeMax = LifeMax;
            NPC.knockBackResist = 0f;
            NPC.boss = true;
            NPC.noGravity = true;
            NPC.noTileCollide = true;
            NPC.lavaImmune = true;
            NPC.npcSlots = 20f;
            NPC.aiStyle = -1;
            NPC.value = Item.buyPrice(gold: 30);
            NPC.HitSound = SoundID.NPCHit4;
            NPC.DeathSound = SoundID.NPCDeath14;
            if (!Main.dedServ)
                Music = MusicLoader.GetMusicSlot(Mod, MusicHoly);
            SceneEffectPriority = SceneEffectPriority.BossHigh;
        }

        // 멀티: 소환되는 순간의 인원수에 맞춰 체력을 조금씩 늘림 (모든 난이도). 서버 / 싱글에서만 불림
        //  싸우는 도중 누가 들어오거나 나가도 체력은 바뀌지 않습니다.
        public override void OnSpawn(IEntitySource source)
        {
            int players = 0;
            foreach (Player p in Main.ActivePlayers)
                players++;
            if (players > 1)
                NPC.life = NPC.lifeMax = LifeFor(NPC.lifeMax, players);
        }

        public static int LifeFor(int life, int players) => (int)Math.Round(life * (1.0 + (double)LifePerExtraPlayer * (players - 1)));

        public override void ModifyTypeName(ref string typeName)
        {
            if (L.Has("boss.wall"))
                typeName = L.T("boss.wall");
        }

        public override void BossLoot(ref int potionType) => potionType = ItemID.SuperHealingPotion;

        // 보상: 시대의 핵 (멀티플레이에서는 참여한 플레이어마다 하나씩)
        public override void ModifyNPCLoot(NPCLoot npcLoot)
        {
            npcLoot.Add(new DropPerPlayerOnThePlayer(ModContent.ItemType<EraCore>(), 1, 1, 1, null));
        }

        public override void OnKill()
        {
            HalluEnding.MarkWallDowned();
        }

        // ================= AI =================
        Player Target => Main.player[NPC.target];

        public override void AI()
        {
            if (Phase == 0) { Phase = 1; Attack = 0; Timer = 0; }
            if (!Main.dedServ)
                Music = MusicLoader.GetMusicSlot(Mod, Phase >= 3 ? MusicCollapse : MusicHoly);

            NPC.TargetClosest(false);
            if (!Target.active || Target.dead)
            {
                NPC.TargetClosest(false);
                if (!Target.active || Target.dead)
                {
                    NPC.velocity.Y -= 0.6f;
                    NPC.EncourageDespawn(10);
                    return;
                }
            }

            Lighting.AddLight(NPC.Center, 0.6f, 0.55f, 0.25f);
            float ratio = NPC.life / (float)NPC.lifeMax;

            // ---- 페이즈 전환 ----
            if (Transition > 0)
            {
                Transition--;
                NPC.dontTakeDamage = true;
                NPC.velocity *= 0.9f;
                if (Main.netMode != NetmodeID.Server)
                    for (int i = 0; i < 3; i++)
                    {
                        Dust d = Dust.NewDustDirect(NPC.position, NPC.width, NPC.height, DustID.Granite, Main.rand.NextFloat(-6, 6), Main.rand.NextFloat(-6, 6), 0, default, 1.6f);
                        d.noGravity = true;
                    }
                if (Transition == 0)
                {
                    NPC.dontTakeDamage = false;
                    Attack = 0; Timer = 0; Cycle = 0;
                }
                return;
            }
            int wanted = ratio > Phase2At ? 1 : ratio > Phase3At ? 2 : 3;
            if (wanted > Phase)
            {
                Phase = wanted;
                Transition = TransitionTicks;
                SoundEngine.PlaySound(SoundID.Roar, NPC.Center);
                SoundEngine.PlaySound(SoundID.Item14 with { Volume = 1.2f, Pitch = -0.4f }, NPC.Center);
                NPC.netUpdate = true;
                return;
            }

            float speedMul = Main.expertMode ? 1.15f : 1f;
            Timer += speedMul;

            switch (Phase)
            {
                case 1: Phase1(); break;
                case 2: Phase2(); break;
                default: Phase3(); break;
            }
        }

        void HoverTo(Vector2 offset, float speed = HoverSpeed, float lerp = 0.07f)
        {
            Vector2 dest = Target.Center + offset;
            Vector2 diff = dest - NPC.Center;
            float dist = diff.Length();
            Vector2 want = dist < 1f ? Vector2.Zero : diff / dist * Math.Min(speed, dist / 8f);
            NPC.velocity = Vector2.Lerp(NPC.velocity, want, lerp);

            // 너무 가까우면 플레이어에게서 멀어지는 쪽으로 밀어냄
            Vector2 away = NPC.Center - Target.Center;
            float d = away.Length();
            if (d < KeepAway && d > 1f)
                NPC.velocity += away / d * (1f - d / KeepAway) * 1.6f;
        }

        void NextAttack(int count)
        {
            Cycle++;
            Attack = (int)(Cycle % count);
            Timer = 0;
            NPC.netUpdate = true;
        }

        Vector2 AimTo(Vector2 from) => (Target.Center - from).SafeNormalize(Vector2.UnitY);
        bool Server => Main.netMode != NetmodeID.MultiplayerClient;

        int Shoot(Vector2 pos, Vector2 vel, int type, float ai0 = 0, float ai1 = 0, float ai2 = 0)
        {
            if (!Server) return -1;
            float mul = type == ModContent.ProjectileType<WallFeather>() ? FeatherDamage
                : type == ModContent.ProjectileType<WallBullet>() ? BulletDamage
                : type == ModContent.ProjectileType<WallFireball>() ? FireDamage : 1f;
            return Projectile.NewProjectile(NPC.GetSource_FromAI(), pos, vel, type, (int)(ProjDamage * mul), 0f, Main.myPlayer, ai0, ai1, ai2);
        }

        int Beam(float angle, int kind) => Shoot(NPC.Center, Vector2.Zero, ModContent.ProjectileType<WallBeam>(), angle, kind, NPC.whoAmI);

        // ---- 1페이즈: 날개 / 깃털 / 레이저 ----
        void Phase1()
        {
            HoverTo(new Vector2((float)Math.Sin(Main.GameUpdateCount * 0.02f) * 320f, -470f));
            int t = (int)Timer;
            switch (Attack)
            {
                case 0: // 깃털 부채꼴 3번
                case 2:
                    if (t == 30 || t == 65 || t == 100)
                    {
                        SoundEngine.PlaySound(SoundID.Item32, NPC.Center);
                        Vector2 aim = AimTo(NPC.Center);
                        int count = Main.expertMode ? 11 : 9;
                        for (int i = 0; i < count; i++)
                        {
                            float a = MathHelper.ToRadians(-40f + 80f * i / (count - 1));
                            Shoot(NPC.Center + new Vector2(0, -20), aim.RotatedBy(a) * 10f, ModContent.ProjectileType<WallFeather>());
                        }
                    }
                    if (t >= 140) NextAttack(4);
                    break;
                case 1: // 조준 레이저 1줄
                    if (t == 10) Beam(AimTo(NPC.Center).ToRotation(), WallBeam.Laser);
                    if (t >= 110) NextAttack(4);
                    break;
                case 3: // 레이저 3줄
                    if (t == 10)
                    {
                        float a = AimTo(NPC.Center).ToRotation();
                        for (int i = -1; i <= 1; i++) Beam(a + i * MathHelper.ToRadians(24f), WallBeam.Laser);
                    }
                    if (t >= 120) NextAttack(4);
                    break;
            }
        }

        // ---- 2페이즈: 불 / 총 / 칼 ----
        void Phase2()
        {
            int t = (int)Timer;
            float side = Cycle % 2 == 0 ? 1f : -1f;
            switch (Attack)
            {
                case 0: // 손바닥 불덩이
                    HoverTo(new Vector2(side * 560f, -300f));
                    if (t >= 30 && t <= 120 && t % 22 == 0)
                    {
                        SoundEngine.PlaySound(SoundID.Item20, NPC.Center);
                        Vector2 palm = PalmPos();
                        Vector2 aim = AimTo(palm);
                        for (int i = -1; i <= 1; i++)
                            Shoot(palm, aim.RotatedBy(i * 0.3f) * 9f, ModContent.ProjectileType<WallFireball>());
                    }
                    if (t >= 150) NextPhase2();
                    break;
                case 1: // 총 연사
                    HoverTo(new Vector2(side * 600f, -260f));
                    if (t >= 40 && t <= 120 && t % 5 == 0)
                    {
                        SoundEngine.PlaySound(SoundID.Item11, NPC.Center);
                        Vector2 muzzle = GunMuzzle();
                        Shoot(muzzle, AimTo(muzzle).RotatedByRandom(0.06f) * 18f, ModContent.ProjectileType<WallBullet>());
                    }
                    if (t >= 150) NextPhase2();
                    break;
                case 2: // 칼 휘두르며 돌진
                    if (t < 35)
                        HoverTo(new Vector2(side * 480f, -120f), 20f, 0.1f);
                    if (t == 35)
                    {
                        SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.3f }, NPC.Center);
                        Vector2 dir = AimTo(NPC.Center);
                        NPC.velocity = dir * 22f;
                        float start = dir.ToRotation() - 1.7f * Math.Sign(dir.X == 0 ? 1 : dir.X);
                        Shoot(NPC.Center, Vector2.Zero, ModContent.ProjectileType<WallSwordSwing>(), NPC.whoAmI, start, Math.Sign(dir.X == 0 ? 1 : dir.X));
                    }
                    if (t > 35 && t < 75) NPC.velocity *= 0.97f;
                    if (t >= 95) NextPhase2();
                    break;
                case DashAttack: // (2페이즈 후반) 경고선 → 검을 들고 돌진. 총·불은 쓰지 않음
                    if (t < 20)
                        HoverTo(new Vector2(side * 520f, -200f), 18f, 0.1f);
                    else
                        NPC.velocity *= 0.85f;
                    if (t == 20)
                    {
                        dashAngle = AimTo(NPC.Center).ToRotation();
                        dashLeft = Vector2.Distance(NPC.Center, Target.Center) * DashDistanceMul;
                        dashEnd = 0;
                        Beam(dashAngle, WallBeam.DashWarn);
                        NPC.netUpdate = true;
                    }
                    if (t == 20 + DashWarnTicks)
                    {
                        SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.5f, Volume = 1.2f }, NPC.Center);
                        Vector2 dir = dashAngle.ToRotationVector2();
                        NPC.velocity = dir * DashSpeed;
                        int sgn = Math.Sign(dir.X == 0 ? 1 : dir.X);
                        Shoot(NPC.Center, Vector2.Zero, ModContent.ProjectileType<WallSwordSwing>(), NPC.whoAmI, dashAngle - 1.7f * sgn, sgn);
                    }
                    if (t > 20 + DashWarnTicks)
                    {
                        if (dashEnd == 0)
                        {
                            // 정한 거리를 다 갈 때까지 같은 속도로 곧게 돌진
                            NPC.velocity = dashAngle.ToRotationVector2() * DashSpeed;
                            dashLeft -= DashSpeed;
                            if ((t - 20 - DashWarnTicks) % 36 == 0)   // 거리가 길면 칼을 다시 휘두름
                            {
                                int sgn = Math.Sign(NPC.velocity.X == 0 ? 1 : NPC.velocity.X);
                                Shoot(NPC.Center, Vector2.Zero, ModContent.ProjectileType<WallSwordSwing>(), NPC.whoAmI, dashAngle - 1.7f * sgn, sgn);
                            }
                            if (dashLeft <= 0f || t >= 20 + DashWarnTicks + DashMaxTicks)
                            {
                                dashLeft = 0f;
                                dashEnd = (int)t;
                                NPC.netUpdate = true;
                            }
                        }
                        else
                        {
                            NPC.velocity *= 0.88f;   // 다 가면 빠르게 멈춘 뒤 원래 패턴으로
                            if (t >= dashEnd + 25) NextPhase2();
                        }
                    }
                    break;
            }
        }

        const int DashAttack = 3;
        float dashAngle;
        float dashLeft;   // 돌진으로 앞으로 더 갈 거리
        int dashEnd;      // 돌진이 끝난 타이머 값 (0이면 아직 돌진 중)
        bool SwordOut => Phase == 2 && ((Attack == 2 && Timer > 35 && Timer < 75)
            || (Attack == DashAttack && Timer > 20 + DashWarnTicks && (dashEnd == 0 || Timer < dashEnd + 10)));

        // 돌진 방향·남은 거리를 멀티플레이에서 맞춤
        public override void SendExtraAI(System.IO.BinaryWriter writer)
        {
            writer.Write(NPC.lifeMax);   // 인원수로 늘어난 체력 (받는 쪽은 스스로 계산하지 않음)
            writer.Write(NPC.life);
            writer.Write(dashAngle);
            writer.Write(dashLeft);
            writer.Write(dashEnd);
        }

        public override void ReceiveExtraAI(System.IO.BinaryReader reader)
        {
            NPC.lifeMax = reader.ReadInt32();
            NPC.life = reader.ReadInt32();
            dashAngle = reader.ReadSingle();
            dashLeft = reader.ReadSingle();
            dashEnd = reader.ReadInt32();
        }

        // 2페이즈 공격 순서: 후반(체력 49.5% 아래)에는 기존 패턴 사이마다 돌진이 한 번씩 끼어듦
        void NextPhase2()
        {
            bool late = NPC.life / (float)NPC.lifeMax <= Phase2Late;
            if (late && Attack != DashAttack)
            {
                Attack = DashAttack;
                Timer = 0;
                NPC.netUpdate = true;
                return;
            }
            NextAttack(3);
        }

        // ---- 3페이즈: 신경망 레이저 ----
        void Phase3()
        {
            HoverTo(new Vector2((float)Math.Cos(Main.GameUpdateCount * 0.015f) * 380f, -460f), 13f);
            int t = (int)Timer;
            switch (Attack)
            {
                case 0: // 오각형 5줄
                    if (t == 10)
                    {
                        float baseA = AimTo(NPC.Center).ToRotation();
                        for (int i = 0; i < 5; i++) Beam(baseA + MathHelper.TwoPi * i / 5f, WallBeam.Neural);
                    }
                    if (t >= 125) NextAttack(3);
                    break;
                case 1: // 조준 신경망 3번
                    if (t == 10 || t == 50 || t == 90) Beam(AimTo(NPC.Center).ToRotation(), WallBeam.NeuralFast);
                    if (t >= 150) NextAttack(3);
                    break;
                case 2: // 오각형 두 겹 (엇갈림) + 깃털 흩뿌리기
                    if (t == 10)
                    {
                        float baseA = AimTo(NPC.Center).ToRotation() + MathHelper.Pi / 5f;
                        for (int i = 0; i < 5; i++) Beam(baseA + MathHelper.TwoPi * i / 5f, WallBeam.Neural);
                    }
                    if (t == 70)
                    {
                        float baseA = AimTo(NPC.Center).ToRotation();
                        for (int i = 0; i < 5; i++) Beam(baseA + MathHelper.TwoPi * i / 5f, WallBeam.Neural);
                    }
                    if (t >= 40 && t <= 100 && t % 20 == 0)
                        for (int i = 0; i < 6; i++)
                            Shoot(NPC.Center, Vector2.UnitY.RotatedBy(MathHelper.TwoPi * i / 6f + t) * 7f, ModContent.ProjectileType<WallFeather>());
                    if (t >= 170) NextAttack(3);
                    break;
            }
        }

        // ================= 팔·무기 위치 (그림 기준 좌표) =================
        // 오른쪽 어깨 / 왼쪽 어깨 (몸 가운데 기준)
        static readonly Vector2 RightShoulder = new Vector2(88f, -18f);
        static readonly Vector2 LeftShoulder = new Vector2(-88f, -18f);

        bool FireArm => Phase == 2 && Attack == 0;
        float GunRotation => (Target.Center - (NPC.Center + RightShoulder + new Vector2(10, -140))).ToRotation();

        Vector2 PalmPos() => NPC.Center + RightShoulder + new Vector2(25 - 14, 30 - 159);
        Vector2 GunMuzzle() => NPC.Center + RightShoulder + new Vector2(10, -140) + GunRotation.ToRotationVector2() * 105f;

        // ================= 그리기 =================
        public override bool PreDraw(SpriteBatch sb, Vector2 screenPos, Color drawColor)
        {
            float t = Main.GlobalTimeWrappedHourly;
            Vector2 c = NPC.Center - screenPos;
            if (Transition > 0)
                c += Main.rand.NextVector2Circular(5f, 5f);
            Color lit = Color.Lerp(drawColor, Color.White, 0.6f);

            // 1페이즈: 날개 (펄럭임)
            if (Phase <= 1 && wings != null && wings.IsLoaded)
            {
                Texture2D w = wings.Value;
                float flap = 1f + 0.07f * (float)Math.Sin(t * 5f);
                sb.Draw(w, c + new Vector2(0, -30), null, lit, 0f, new Vector2(w.Width / 2f, w.Height * 0.62f), new Vector2(1f, flap), SpriteEffects.None, 0f);
            }

            // 2·3페이즈: 팔
            if (Phase >= 2)
                DrawArms(sb, c, lit, t);

            // 몸
            Texture2D body = Phase >= 3 && body3 != null ? body3.Value : Phase == 2 && body2 != null ? body2.Value : TextureAssets.Npc[Type].Value;
            float pulse = 1f + 0.015f * (float)Math.Sin(t * 3f);
            sb.Draw(body, c, null, lit, NPC.rotation, body.Size() / 2f, pulse, SpriteEffects.None, 0f);
            sb.Draw(body, c, null, new Color(255, 230, 150, 0) * (0.15f + 0.1f * (float)Math.Sin(t * 4f)), NPC.rotation, body.Size() / 2f, pulse * 1.03f, SpriteEffects.None, 0f);

            if (Transition > 0)
            {
                float f = Transition / TransitionTicks;
                sb.Draw(body, c, null, new Color(255, 255, 255, 0) * f, NPC.rotation, body.Size() / 2f, pulse * (1.1f - 0.1f * f), SpriteEffects.None, 0f);
            }
            return false;
        }

        void DrawArms(SpriteBatch sb, Vector2 c, Color lit, float t)
        {
            if (armHang == null) return;
            if (Phase == 2)
            {
                // 왼팔: 늘어뜨린 팔 + 칼 (휘두르는 중이 아닐 때만)
                Texture2D a = armHang.Value;
                float sway = 0.12f * (float)Math.Sin(t * 2f);
                Vector2 sh = c + LeftShoulder;
                sb.Draw(a, sh, null, lit, sway, new Vector2(29, 10), 1f, SpriteEffects.None, 0f);
                if (!SwordOut)
                {
                    Vector2 hand = sh + new Vector2(16 - 29, 140 - 10).RotatedBy(sway);
                    Texture2D s = sword.Value;
                    sb.Draw(s, hand, null, lit, sway + 0.25f, new Vector2(26, 40), 1f, SpriteEffects.None, 0f);
                }

                // 오른팔: 불 공격 중이면 손바닥, 아니면 총을 든 팔
                if (FireArm)
                {
                    Texture2D p = armPalm.Value;
                    sb.Draw(p, c + RightShoulder, null, lit, 0f, new Vector2(14, 159), 1f, SpriteEffects.None, 0f);
                    float glow = 0.5f + 0.5f * (float)Math.Sin(t * 10f);
                    sb.Draw(p, c + RightShoulder, null, new Color(255, 200, 90, 0) * (0.3f * glow), 0f, new Vector2(14, 159), 1.02f, SpriteEffects.None, 0f);
                }
                else
                {
                    Texture2D r = armRaise.Value;
                    sb.Draw(r, c + RightShoulder, null, lit, 0f, new Vector2(19, 159), 1f, SpriteEffects.None, 0f);
                    Texture2D g = gun.Value;
                    float rot = GunRotation;
                    bool left = Math.Cos(rot) < 0;
                    if (Attack != DashAttack)   // 돌진 중에는 총을 들지 않음
                        sb.Draw(g, c + RightShoulder + new Vector2(10, -140), null, lit, rot, new Vector2(48, 30), 1f, left ? SpriteEffects.FlipVertically : SpriteEffects.None, 0f);
                }
            }
            else
            {
                // 3페이즈: 할퀴는 팔(왼쪽, 흔들림) + 손바닥 팔(오른쪽, 빛남)
                Texture2D s = armSwipe.Value;
                float swing = 0.35f * (float)Math.Sin(t * 3.2f);
                sb.Draw(s, c + LeftShoulder, null, lit, swing, new Vector2(164 - 19, 13), 1f, SpriteEffects.FlipHorizontally, 0f);
                Texture2D p = armPalm.Value;
                sb.Draw(p, c + RightShoulder, null, lit, -0.1f * (float)Math.Sin(t * 2.5f), new Vector2(14, 159), 1f, SpriteEffects.None, 0f);
                float glow = 0.5f + 0.5f * (float)Math.Sin(t * 6f);
                sb.Draw(p, c + RightShoulder, null, new Color(150, 240, 255, 0) * (0.35f * glow), -0.1f * (float)Math.Sin(t * 2.5f), new Vector2(14, 159), 1.02f, SpriteEffects.None, 0f);
            }
        }
    }
}
