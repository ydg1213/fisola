using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using fisola.Content.Hallucination.Boss;
using fisola.Content.Locale;
using fisola.Content.Net;

namespace fisola.Content.Hallucination.Ouro
{
    // ================================================================
    //  우로보로스 (문로드 이후 보스, 2페이즈)
    //   자기 꼬리를 문 지렁이형 보스. 머리와 꼬리가 떨어지는 일이 없습니다.
    //   - 이 NPC는 머리이고, 몸 마디(OuroborosBody)들은 머리의 상태로 자기 자리를 계산합니다.
    //   1페이즈 (100~50%): 구르기, ∞ 모양, 가두기, 바퀴살 레이저
    //   2페이즈 (50~0%):  공격이 끝날 때마다 방금 쓴 공격이 '깨진 모습'으로 한 번 더 반복됨
    //   체력이 75%, 50%, 25%가 될 때마다 금빛 보호막을 두르고, 풀릴 때까지 공격만 합니다.
    //   처음 만날 때(할루의 질문 직후)는 대사를 하는 동안 싸움이 시작되지 않습니다.
    // ================================================================
    [AutoloadBossHead]
    public class Ouroboros : ModNPC
    {
        // ===== 조정하기 쉬운 숫자들 =====
        public const int LifeMax = 1300000;
        const int Defense = 80;
        const int HeadDamage = 130;
        public const int BodyDamage = 100;
        const int ProjDamage = 72;                 // 비늘·눈·레이저 피해 (게임이 난이도에 맞춰 키움)
        const float Phase2At = 0.5f;
        // 보호막: 체력이 이 비율에 닿을 때마다 GuardTicks 동안 무적 (60 = 1초). 한 번에 큰 피해를 줘도 건너뛸 수 없음
        static readonly float[] GuardAt = { 0.75f, 0.5f, 0.25f };
        const int GuardTicks = 600;
        public const int Segments = 60;            // 머리를 포함한 마디 수
        const float Spacing = 46f;                 // 마디 사이 거리
        const float Perimeter = Segments * Spacing;
        const int SpeechTicks = 500, ShortIntroTicks = 110, TransitionTicks = 110;
        const float RollSpeed = 25f;
        const float RollDistanceMul = 2f;          // 구르는 거리 = 경고선이 뜰 때 플레이어와의 거리 × 이 값
        const float SkyLimit = 690f;               // 이보다 위는 카메라가 비추지 못함
        const float RollMin = 1000f, RollMax = 2200f;

        // 배경 음악: 1페이즈 / 2페이즈 (파일 안의 LOOPSTART 표시 덕분에 끊기지 않고 반복됨)
        const string MusicCoil = "Content/Hallucination/Ouro/Music/OuroborosCoil";
        const string MusicBroken = "Content/Hallucination/Ouro/Music/OuroborosBroken";

        public override string Texture => "fisola/Content/Hallucination/Ouro/Ouroboros";

        public enum Act { Intro, Roll, Infinity, Cage, Spokes, Echo, Transition }

        // ai[0] 지금 하는 일, ai[1] 타이머, ai[2] 공격 순서, ai[3] 1이면 첫 만남(대사 있음)
        public Act State { get => (Act)(int)NPC.ai[0]; private set => NPC.ai[0] = (int)value; }
        public ref float Timer => ref NPC.ai[1];
        ref float Cycle => ref NPC.ai[2];
        public bool FirstMeeting => NPC.ai[3] == 1f;

        // ---- 고리의 상태 (멀티에서 함께 맞춤) ----
        public Vector2 RingCenter;
        Vector2 ringVel;
        float phase;           // 머리가 고리의 어디에 있는지 (0~1)
        float turn;            // 고리 전체의 기울기
        float size = 0.25f;    // 고리 크기 배율
        int shapeFrom, shapeTo;
        float morph = 1f;      // 모양이 바뀌는 정도 (0 → 1)
        public float Ghost = 1f;   // 1이면 흐릿하고 부딪혀도 아프지 않음, 0이면 단단함
        bool phase2, broken;       // broken: 깨진 반복 중
        bool ready, spawned, announced;
        Act lastAttack;
        float dashAngle, dashLeft;
        int dashStep, rolls;
        int guard;             // 보호막이 남은 시간
        int guardsUsed;        // 지금까지 두른 보호막 수

        public bool Broken => broken;
        public bool Phase2 => phase2;
        public bool Guarded => guard > 0;

        // 방금 쓴 공격의 기록 (서버 / 싱글). 2페이즈에서 깨진 모습으로 다시 나옴
        struct Note { public int Time; public Vector2 Offset, Velocity; public int Kind; public float Angle; }
        readonly List<Note> tape = new List<Note>();
        Vector2 echoOrigin;

        static bool Server => Main.netMode != NetmodeID.MultiplayerClient;
        Player Target => Main.player[NPC.target];

        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[Type] = 1;
            NPCID.Sets.MPAllowedEnemies[Type] = true;
            NPCID.Sets.BossBestiaryPriority.Add(Type);
            NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, new NPCID.Sets.NPCBestiaryDrawModifiers() { Hide = true });
            ImmuneTo(Type);
        }

        internal static void ImmuneTo(int type)
        {
            foreach (int buff in new[] { BuffID.Confused, BuffID.Poisoned, BuffID.OnFire, BuffID.Frostburn, BuffID.CursedInferno, BuffID.Ichor, BuffID.Venom })
                NPCID.Sets.SpecificDebuffImmunity[type][buff] = true;
        }

        public override void SetDefaults()
        {
            NPC.width = 60;
            NPC.height = 60;
            NPC.damage = HeadDamage;
            NPC.defense = Defense;
            NPC.lifeMax = LifeMax;
            NPC.knockBackResist = 0f;
            NPC.boss = true;
            NPC.noGravity = true;
            NPC.noTileCollide = true;
            NPC.lavaImmune = true;
            NPC.npcSlots = 20f;
            NPC.aiStyle = -1;
            NPC.value = Item.buyPrice(gold: 40);
            NPC.HitSound = SoundID.NPCHit2;
            NPC.DeathSound = SoundID.NPCDeath10;
            if (!Main.dedServ)
                Music = MusicLoader.GetMusicSlot(Mod, MusicCoil);
            SceneEffectPriority = SceneEffectPriority.BossHigh;
        }

        public override void OnSpawn(IEntitySource source) => BossLife.ApplyOnSpawn(NPC);

        public override void ModifyTypeName(ref string typeName)
        {
            if (L.Has("boss.ouro"))
                typeName = L.T("boss.ouro");
        }

        public override void BossLoot(ref int potionType) => potionType = ItemID.SuperHealingPotion;

        public override void ModifyNPCLoot(NPCLoot npcLoot) =>
            BossDrops.Add(npcLoot, ModContent.ItemType<OuroborosBag>(),
                (ModContent.ItemType<OuroRing>(), 1), (ModContent.ItemType<DeadEndPath>(), OuroQuest.PathCost));

        public override void OnKill() => OuroWorld.MarkDowned();

        public override bool CanHitPlayer(Player target, ref int cooldownSlot) => Ghost < 0.15f;

        // ================= 소환 (클라이언트에서 부르면 서버에 부탁) =================
        public static void Summon(Player player, bool firstMeeting)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
            {
                ModPacket p = FisolaNet.Packet(FisolaNet.CallOuroboros);
                p.Write(firstMeeting);
                p.Send();
                return;
            }
            int type = ModContent.NPCType<Ouroboros>();
            if (!player.active || player.dead || NPC.AnyNPCs(type))
                return;
            Vector2 at = player.Center + new Vector2(0f, -560f);
            int i = NPC.NewNPC(player.GetSource_FromThis(), (int)at.X, (int)at.Y, type, 0, 0f, 0f, 0f, firstMeeting ? 1f : 0f, player.whoAmI);
            if (Main.netMode == NetmodeID.Server && i < Main.maxNPCs)
                NetMessage.SendData(MessageID.SyncNPC, number: i);
        }

        // ================= 마디 자리 =================
        Vector2 PathPoint(float u)
        {
            Vector2 p = Vector2.Lerp(OuroPath.At(shapeFrom, u), OuroPath.At(shapeTo, u), MathHelper.SmoothStep(0f, 1f, morph));
            return p.RotatedBy(turn) * Perimeter * size;
        }

        float Seat(int index) => phase - index / (float)Segments;
        public Vector2 SegmentCenter(int index) => RingCenter + PathPoint(Seat(index));
        public float SegmentRotation(int index)
        {
            float u = Seat(index);
            return (PathPoint(u + 0.004f) - PathPoint(u - 0.004f)).ToRotation();
        }

        // 깨진 구르기에서는 마디가 둘씩 번갈아 비어 있음 (그 틈으로 지나갈 수 있음)
        public bool SegmentSolid(int index) => Ghost < 0.15f && !(broken && State == Act.Roll && index / 6 % 2 == 1);

        // ================= 보호막 =================
        int GuardLife(int index) => Math.Max(1, (int)(NPC.lifeMax * GuardAt[index]));

        // 다음 보호막이 뜨는 체력 아래로는 한 번에 깎이지 않게 함 (머리와 마디가 함께 씀)
        internal void CapHit(ref NPC.HitModifiers modifiers)
        {
            modifiers.ModifyHitInfo += (ref NPC.HitInfo info) =>
            {
                if (guardsUsed >= GuardAt.Length)
                    return;
                info.InstantKill = false;
                info.Damage = Math.Min(info.Damage, Math.Max(1, NPC.life - GuardLife(guardsUsed)));
            };
        }

        public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers) => CapHit(ref modifiers);

        // 지금 내려갈 수 있는 가장 낮은 체력: 보호막 중이면 그 보호막의 체력, 아니면 다음 보호막의 체력
        int LifeFloor => Guarded ? GuardLife(guardsUsed - 1) : guardsUsed < GuardAt.Length ? GuardLife(guardsUsed) : 0;

        // 멀티에서 늦게 도착한 피해처럼 CapHit을 거치지 않은 피해도 여기서 되돌림
        void HoldLife()
        {
            if (NPC.life >= LifeFloor)
                return;
            NPC.life = LifeFloor;
            NPC.netUpdate = true;
        }

        public override bool CheckDead()
        {
            if (LifeFloor <= 0)
                return true;
            HoldLife();
            return false;
        }

        void UpdateGuard()
        {
            if (Server && guard <= 0 && State != Act.Intro && guardsUsed < GuardAt.Length && NPC.life <= GuardLife(guardsUsed))
            {
                guardsUsed++;
                guard = GuardTicks;
                NPC.netUpdate = true;
            }
            if (guard > 0)
            {
                if (State == Act.Transition)
                    guard = GuardTicks;      // 페이즈가 바뀌는 연출이 끝난 뒤부터 셈
                else
                    guard--;
            }
            if (!Main.dedServ && Guarded != guardShown)
            {
                guardShown = Guarded;
                SoundEngine.PlaySound(Guarded ? SoundID.Item29 with { Pitch = -0.5f, Volume = 1.2f } : SoundID.Item27 with { Pitch = -0.4f, Volume = 1.3f }, RingCenter);
                for (int i = 0; i < Segments; i += 2)
                {
                    Dust d = Dust.NewDustPerfect(SegmentCenter(i), DustID.GoldFlame, Main.rand.NextVector2Circular(6f, 6f), 0, default, 1.8f);
                    d.noGravity = true;
                }
            }
            NPC.dontTakeDamage = Guarded || State == Act.Intro || State == Act.Transition;
        }
        bool guardShown;

        // ================= AI =================
        public override void AI()
        {
            if (!Main.dedServ)
                Music = MusicLoader.GetMusicSlot(Mod, phase2 ? MusicBroken : MusicCoil);
            if (!ready)
            {
                ready = true;
                RingCenter = NPC.Center;
                NPC.velocity = Vector2.Zero;
            }
            if (Server && !spawned)
            {
                spawned = true;
                SpawnBody();
            }

            if (NPC.target < 0 || NPC.target >= Main.maxPlayers || !Target.active || Target.dead)
                NPC.TargetClosest(false);
            if (!Target.active || Target.dead || Vector2.Distance(Target.Center, RingCenter) > 7000f)
            {
                // 상대가 없으면 흐려지며 하늘로 사라짐
                NPC.dontTakeDamage = true;
                Ghost = Math.Min(1f, Ghost + 0.03f);
                ringVel = Vector2.Lerp(ringVel, new Vector2(0f, -24f), 0.04f);
                NPC.EncourageDespawn(60);
                FinishTick(0.002f);
                return;
            }

            HoldLife();
            Timer++;
            switch (State)
            {
                case Act.Intro: Intro(); break;
                case Act.Roll: Roll(); break;
                case Act.Infinity: InfinityEyes(); break;
                case Act.Cage: Cage(); break;
                case Act.Spokes: Spokes(); break;
                case Act.Echo: Echo(); break;
                case Act.Transition: Transition(); break;
            }
            UpdateGuard();
        }

        // 고리를 움직이고 머리를 제자리에 놓음 (spin = 이번 프레임에 도는 양, 한 바퀴 = 1)
        void FinishTick(float spin)
        {
            phase += spin;
            phase -= (float)Math.Floor(phase);
            if (morph < 1f)
                morph = Math.Min(1f, morph + 1f / 50f);
            RingCenter += ringVel;
            NPC.velocity = SegmentCenter(0) - NPC.Center;   // 이번 프레임이 끝나면 정확히 그 자리에 도착함
            NPC.rotation = SegmentRotation(0);
            Lighting.AddLight(NPC.Center, 0.5f, 0.45f, 0.25f);
        }

        void Steer(Vector2 dest, float maxSpeed, float lerp = 0.08f)
        {
            dest.Y = Math.Max(dest.Y, SkyLimit + Perimeter * size / MathHelper.TwoPi);   // 화면에 보이지 않는 월드 꼭대기로는 올라가지 않음
            Vector2 diff = dest - RingCenter;
            float d = diff.Length();
            Vector2 want = d < 1f ? Vector2.Zero : diff / d * Math.Min(maxSpeed, d / 6f);
            ringVel = Vector2.Lerp(ringVel, want, lerp);
        }

        void Shape(int to)
        {
            if (shapeTo == to)
                return;
            shapeFrom = shapeTo;
            shapeTo = to;
            morph = 0f;
        }

        void Resize(float to, float lerp = 0.05f) => size = MathHelper.Lerp(size, to, lerp);
        void Fade(float to, float step = 0.035f) => Ghost = Ghost < to ? Math.Min(to, Ghost + step) : Math.Max(to, Ghost - step);

        static readonly Act[] Order = { Act.Roll, Act.Infinity, Act.Cage, Act.Spokes };

        void Enter(Act next)
        {
            State = next;
            Timer = 0;
            dashStep = 0;
            rolls = 0;
            NPC.TargetClosest(false);
            NPC.netUpdate = true;
        }

        // 공격 하나가 끝났을 때. 2페이즈면 방금 쓴 공격을 깨진 모습으로 한 번 더
        void EndAttack()
        {
            if (!phase2 && NPC.life <= NPC.lifeMax * Phase2At)
            {
                Enter(Act.Transition);
                return;
            }
            if (phase2 && !broken)
            {
                lastAttack = State;
                broken = true;
                echoOrigin = Target.Center;
                Enter(lastAttack == Act.Roll ? Act.Roll : Act.Echo);
                return;
            }
            broken = false;
            tape.Clear();
            Cycle++;
            Enter(Order[(int)Cycle % Order.Length]);
        }

        // 체력이 절반 아래로 내려가면 하던 공격을 끊고 전환
        bool CheckTransition()
        {
            if (phase2 || NPC.life > NPC.lifeMax * Phase2At)
                return false;
            Enter(Act.Transition);
            return true;
        }

        // ---- 등장 ----
        void Intro()
        {
            Shape(OuroPath.Circle);
            Resize(0.8f, 0.03f);
            Ghost = Math.Max(0.2f, 1f - Timer / 90f);   // 0.15보다 커서 부딪혀도 아프지 않음
            Steer(Target.Center + new Vector2(0f, -470f), 14f);
            if (!announced && !Main.dedServ)
            {
                announced = true;
                FText.Chat(L.F("msg.ouroAwake", L.T("boss.ouro")), new Color(175, 75, 255));
            }
            if (Timer == 1)
                SoundEngine.PlaySound(SoundID.Roar with { Pitch = -0.5f, Volume = 1.2f }, NPC.Center);
            if (FirstMeeting && (Timer == OuroSpeech.Start0 || Timer == OuroSpeech.Start1))
                SoundEngine.PlaySound(SoundID.Zombie105 with { Pitch = -0.6f, Volume = 0.7f }, NPC.Center);
            if (Timer >= (FirstMeeting ? SpeechTicks : ShortIntroTicks))
            {
                SoundEngine.PlaySound(SoundID.Roar with { Pitch = -0.3f }, NPC.Center);
                Enter(Order[0]);
            }
            FinishTick(0.0022f);
        }

        // ---- 페이즈 전환: 몸이 어긋나기 시작함 ----
        void Transition()
        {
            phase2 = true;
            broken = false;
            tape.Clear();
            Shape(OuroPath.Flower);
            Resize(0.8f);
            Fade(0.4f);
            Steer(Target.Center + new Vector2(0f, -430f), 16f);
            if (Timer == 1 || Timer == 40 || Timer == 80)
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.5f + Timer * 0.005f, Volume = 1.1f }, NPC.Center);
            if (Timer >= TransitionTicks)
            {
                SoundEngine.PlaySound(SoundID.Roar, NPC.Center);
                Cycle = 0;
                Enter(Order[0]);
            }
            FinishTick(0.012f);
        }

        // ---- 구르기: 경고선 → 고리째 굴러서 지나감. 고리 안쪽은 비어 있음 ----
        //  깨진 구르기: 마디가 번갈아 비고, 가다가 멈춘 뒤 다시 겨눠서 이어 구름
        void Roll()
        {
            if (rolls == 0 && dashStep == 0 && Timer == 1 && !broken) tape.Clear();
            Shape(OuroPath.Circle);
            Resize(0.62f, 0.08f);
            float radius = Perimeter * size / MathHelper.TwoPi;
            int warn = broken ? 34 : 48;
            const int Total = 2;       // 구르는 횟수
            float spin = 0.004f;

            if (dashStep == 0)   // 옆으로 비켜서며 겨눔
            {
                if (CheckTransition()) { FinishTick(spin); return; }
                float side = (RingCenter.X < Target.Center.X ? -1f : 1f);
                Fade(rolls == 0 && Timer < 40 ? 0.6f : 0f);
                bool stay = broken && rolls > 0;   // 깨진 구르기의 두 번째는 멈춘 자리에서 바로
                if (stay) ringVel *= 0.8f;
                else Steer(Target.Center + new Vector2(side * 820f, -60f), 26f, 0.12f);
                if (Timer >= (stay ? 14 : 58))
                {
                    dashAngle = (Target.Center - RingCenter).ToRotation();
                    dashLeft = MathHelper.Clamp(Vector2.Distance(RingCenter, Target.Center) * RollDistanceMul, RollMin, RollMax);
                    if (broken) dashLeft *= rolls == 0 ? 0.5f : 1f;
                    dashStep = 1;
                    Timer = 0;
                    Beam(dashAngle, OuroBeam.RollWarn, radius);
                    NPC.netUpdate = true;
                }
            }
            else if (dashStep == 1)   // 경고선
            {
                Fade(0f, 0.06f);
                ringVel *= 0.8f;
                spin = 0.004f + 0.02f * Timer / warn * (Math.Cos(dashAngle) < 0 ? -1 : 1);
                if (Timer >= warn)
                {
                    dashStep = 2;
                    Timer = 0;
                    SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.4f, Volume = 1.2f }, RingCenter);
                    NPC.netUpdate = true;
                }
            }
            else if (dashStep == 2)   // 구름
            {
                Ghost = 0f;
                ringVel = dashAngle.ToRotationVector2() * RollSpeed;
                dashLeft -= RollSpeed;
                spin = RollSpeed / (Perimeter * size) * (Math.Cos(dashAngle) < 0 ? -1 : 1);
                if (!broken && Timer % 14 == 0)   // 지나간 자리에 비늘을 흘림
                {
                    Vector2 n = (dashAngle + MathHelper.PiOver2).ToRotationVector2();
                    Shard(RingCenter + n * radius, n * 3.5f);
                    Shard(RingCenter - n * radius, -n * 3.5f);
                }
                if (dashLeft <= 0f)
                {
                    dashStep = 3;
                    Timer = 0;
                    NPC.netUpdate = true;
                    if (broken)
                        SoundEngine.PlaySound(SoundID.Item93 with { Pitch = 0.5f }, RingCenter);
                }
            }
            else   // 멈춤
            {
                ringVel *= broken ? 0.6f : 0.9f;
                if (Timer >= (broken ? 16 : 26))
                {
                    rolls++;
                    if (rolls >= Total)
                    {
                        EndAttack();
                        FinishTick(spin);
                        return;
                    }
                    dashStep = 0;
                    Timer = 1;
                    NPC.netUpdate = true;
                }
            }
            FinishTick(spin);
        }

        // ---- ∞ 모양: 두 고리의 눈에서 천천히 따라오는 눈알을 쏨 ----
        void InfinityEyes()
        {
            if (CheckTransition()) { FinishTick(0f); return; }
            if (Timer == 1) tape.Clear();
            Shape(OuroPath.Infinity);
            Resize(0.85f);
            Fade(Timer < 55 ? 0.6f : 0f);
            turn = 0.12f * (float)Math.Sin(Timer * 0.025f);
            Steer(Target.Center + new Vector2((float)Math.Sin(Timer * 0.018f) * 180f, -360f), 15f);
            int step = Main.expertMode ? 16 : 20;
            if (Timer >= 65 && Timer <= 270 && Timer % step == 0)
            {
                bool right = (int)(Timer / step) % 2 == 0;
                Vector2 from = RingCenter + new Vector2(right ? 240f : -240f, 0f).RotatedBy(turn);
                SoundEngine.PlaySound(SoundID.Item8 with { Pitch = -0.4f }, from);
                Vector2 aim = (Target.Center - from).SafeNormalize(Vector2.UnitY);
                for (int i = -1; i <= 1; i++)
                    Fire(from, aim.RotatedBy(i * 0.42f) * 6.5f, OuroShot.Eye);
            }
            if (Timer >= 310)
            {
                EndAttack();
                turn = 0f;
            }
            FinishTick(0.005f);
        }

        // ---- 가두기: 플레이어를 둘러싸고 안쪽으로 비늘을 쏨 ----
        void Cage()
        {
            if (CheckTransition()) { FinishTick(0f); return; }
            if (Timer == 1) tape.Clear();
            Shape(OuroPath.Circle);
            Resize(1.12f, 0.06f);
            if (Timer < 75)
            {
                Fade(0.7f, 0.06f);
                Steer(Target.Center, 34f, 0.16f);
            }
            else
            {
                Fade(0f, 0.025f);          // 단단해지기까지 0.5초 남짓
                Steer(Target.Center, 2.2f, 0.05f);
            }
            if (Timer == 75)
                SoundEngine.PlaySound(SoundID.Item15 with { Pitch = -0.6f, Volume = 1.2f }, RingCenter);
            float radius = Perimeter * size / MathHelper.TwoPi;
            int step = Main.expertMode ? 34 : 42;
            if (Timer >= 120 && Timer <= 330 && (Timer - 120) % step == 0)
            {
                int volley = (int)(Timer - 120) / step;
                SoundEngine.PlaySound(SoundID.Item17 with { Pitch = -0.5f }, RingCenter);
                const int Count = 9;
                for (int i = 0; i < Count; i++)
                {
                    float a = MathHelper.TwoPi * (i + (volley % 2) * 0.5f) / Count + volley * 0.35f;
                    Vector2 dir = a.ToRotationVector2();
                    // 한가운데를 조금 비껴 지나가게 해서 숨을 자리를 남김
                    Vector2 inward = -dir.RotatedBy(volley % 2 == 0 ? 0.3f : -0.3f);
                    Shard(RingCenter + dir * (radius - 20f), inward * 6f);
                }
            }
            if (Timer >= 375)
                EndAttack();
            FinishTick(0.0045f);
        }

        // ---- 바퀴살: 고리 한가운데에서 여덟 갈래 레이저 ----
        void Spokes()
        {
            if (CheckTransition()) { FinishTick(0f); return; }
            if (Timer == 1) tape.Clear();
            Shape(OuroPath.Flower);
            Resize(0.6f);
            Fade(Timer < 40 ? 0.6f : 0f);
            bool firing = Timer % 80 >= 20 && Timer > 60;
            Steer(Target.Center + new Vector2(0f, -400f), firing ? 1.5f : 18f, 0.1f);
            if (Timer == 60 || Timer == 140 || Timer == 220)
            {
                // 첫째·셋째는 플레이어를 사이에 두고, 둘째는 정확히 겨눔
                float a = (Target.Center - RingCenter).ToRotation() + (Timer == 140 ? 0f : MathHelper.Pi / 8f);
                for (int i = 0; i < 8; i++)
                    Beam(a + MathHelper.TwoPi * i / 8f, OuroBeam.Ray, 0f);
            }
            if (Timer >= 310)
                EndAttack();
            FinishTick(0.008f);
        }

        // ---- 깨진 반복: 방금 쓴 공격이 빠지고 어긋난 채 다시 나옴 ----
        void Echo()
        {
            broken = true;
            Shape(OuroPath.Flower);
            Resize(0.7f);
            Fade(0.55f);
            Steer(Target.Center + new Vector2(0f, -440f), 13f);
            const float Speed = 1.7f;   // 원래보다 빨리 감기
            const int Lead = 40;
            if (Timer == Lead / 2)
                SoundEngine.PlaySound(SoundID.Item93 with { Pitch = -0.3f, Volume = 1.2f }, RingCenter);
            int end = Lead + 40;
            if (Server)
            {
                float before = (Timer - 1 - Lead) * Speed, now = (Timer - Lead) * Speed;
                int first = tape.Count > 0 ? tape[0].Time : 0;
                for (int i = 0; i < tape.Count; i++)
                {
                    Note n = tape[i];
                    float at = n.Time - first;
                    end = Math.Max(end, Lead + (int)(at / Speed) + 70);
                    if (at <= before || at > now || Main.rand.Next(100) < 38)   // 열에 넷은 빠짐
                        continue;
                    if (n.Kind == NoteBeam)
                        Spawn(RingCenter, Vector2.Zero, ModContent.ProjectileType<OuroBeam>(), n.Angle + Main.rand.Next(-2, 3) * 0.13f, OuroBeam.BrokenRay, 0f);
                    else
                        Spawn(echoOrigin + n.Offset + new Vector2(Main.rand.Next(-3, 4), Main.rand.Next(-3, 4)) * 24f, n.Velocity,
                            ModContent.ProjectileType<OuroShot>(), n.Kind, Main.rand.Next(2) == 0 ? 0.6f : -0.6f, 1f);
                }
                if (Timer >= end)
                    EndAttack();
            }
            FinishTick(Main.GameUpdateCount % 24 < 6 ? -0.006f : 0.006f);   // 돌다가 자꾸 끊김
        }

        // ================= 발사 =================
        const int NoteBeam = 9;

        void Shard(Vector2 pos, Vector2 vel) => Fire(pos, vel, OuroShot.Scale);

        void Fire(Vector2 pos, Vector2 vel, int kind)
        {
            if (!Server) return;
            tape.Add(new Note { Time = (int)Timer, Offset = pos - Target.Center, Velocity = vel, Kind = kind });
            Spawn(pos, vel, ModContent.ProjectileType<OuroShot>(), kind, 0f, 0f);
        }

        void Beam(float angle, int kind, float radius)
        {
            if (!Server) return;
            if (kind == OuroBeam.Ray)
                tape.Add(new Note { Time = (int)Timer, Kind = NoteBeam, Angle = angle });
            Spawn(RingCenter, Vector2.Zero, ModContent.ProjectileType<OuroBeam>(), angle, kind, radius);
        }

        void Spawn(Vector2 pos, Vector2 vel, int type, float ai0, float ai1, float ai2) =>
            Projectile.NewProjectile(NPC.GetSource_FromAI(), pos, vel, type, ProjDamage, 0f, Main.myPlayer, ai0, ai1, ai2);

        void SpawnBody()
        {
            int type = ModContent.NPCType<OuroborosBody>();
            for (int i = 1; i < Segments; i++)
            {
                Vector2 at = SegmentCenter(i);
                int n = NPC.NewNPC(NPC.GetSource_FromAI(), (int)at.X, (int)at.Y, type, NPC.whoAmI, i, NPC.whoAmI);
                if (n >= Main.maxNPCs)
                    continue;
                Main.npc[n].realLife = NPC.whoAmI;
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.SyncNPC, number: n);
            }
        }

        // ================= 멀티 =================
        public override void SendExtraAI(BinaryWriter w)
        {
            BossLife.Send(NPC, w);
            w.WriteVector2(RingCenter);
            w.WriteVector2(ringVel);
            w.Write(phase); w.Write(turn); w.Write(size); w.Write(morph); w.Write(Ghost);
            w.Write((byte)shapeFrom); w.Write((byte)shapeTo);
            w.Write(phase2); w.Write(broken);
            w.Write(dashAngle); w.Write(dashLeft);
            w.Write((byte)dashStep); w.Write((byte)rolls);
            w.Write((short)guard); w.Write((byte)guardsUsed);
        }

        public override void ReceiveExtraAI(BinaryReader r)
        {
            BossLife.Receive(NPC, r);
            RingCenter = r.ReadVector2();
            ringVel = r.ReadVector2();
            phase = r.ReadSingle(); turn = r.ReadSingle(); size = r.ReadSingle(); morph = r.ReadSingle(); Ghost = r.ReadSingle();
            shapeFrom = r.ReadByte(); shapeTo = r.ReadByte();
            phase2 = r.ReadBoolean(); broken = r.ReadBoolean();
            dashAngle = r.ReadSingle(); dashLeft = r.ReadSingle();
            dashStep = r.ReadByte(); rolls = r.ReadByte();
            guard = r.ReadInt16(); guardsUsed = r.ReadByte();
            ready = true;
        }

        // ================= 그리기 =================
        static Asset<Texture2D> teeth;
        public override void Load()
        {
            if (!Main.dedServ)
                teeth = ModContent.Request<Texture2D>("fisola/Content/Hallucination/Ouro/OuroborosTeeth");
        }
        public override void Unload() => teeth = null;

        public override void BossHeadRotation(ref float rotation) => rotation = 0f;

        public override bool PreDraw(SpriteBatch sb, Vector2 screenPos, Color drawColor)
        {
            Draw(sb, TextureAssets.Npc[Type].Value, null, NPC.Center - screenPos, NPC.rotation, drawColor, 1f, 0, true);

            // 꼬리 끝을 입안에 한 번 더 그리고, 그 위에 이빨을 덮어서 꼬리를 물고 있는 모습이 되게 함
            const int Tail = Segments - 1;
            Texture2D body = TextureAssets.Npc[ModContent.NPCType<OuroborosBody>()].Value;
            Draw(sb, body, body.Frame(1, OuroborosBody.Frames, 0, OuroborosBody.TailFrame), SegmentCenter(Tail) - screenPos, SegmentRotation(Tail), drawColor, OuroborosBody.TailScale, 0, true);
            Draw(sb, teeth.Value, null, NPC.Center - screenPos, NPC.rotation, drawColor, 1f, 0, true);
            return false;
        }

        // 머리와 마디가 함께 쓰는 그리기: 흐려짐, 2페이즈의 색 갈라짐과 어긋남
        internal void Draw(SpriteBatch sb, Texture2D tex, Rectangle? frame, Vector2 pos, float rot, Color light, float scale, int index, bool solid)
        {
            Vector2 origin = (frame?.Size() ?? tex.Size()) / 2f;
            float alpha = (1f - Ghost * 0.75f) * (solid || Ghost >= 0.15f ? 1f : 0.22f);
            if (State == Act.Intro)
                alpha *= MathHelper.Clamp(Timer / 60f, 0f, 1f);
            Color c = Color.Lerp(light, Color.White, 0.65f) * alpha;

            if (phase2)
            {
                // 몇 마디씩 묶여서 가끔 옆으로 어긋남
                uint tick = Main.GameUpdateCount / 5;
                int h = (int)((tick * 7919 + (uint)(index / 4) * 104729) % 23);
                float tear = broken ? (h < 9 ? (h - 4) * 5f : 0f) : (h < 2 ? (h * 2 - 1) * 7f : 0f);
                pos += new Vector2(tear, 0f);
                float split = broken ? 5f : 2.5f;
                sb.Draw(tex, pos + new Vector2(-split, 0f), frame, new Color(255, 60, 170, 0) * 0.5f * alpha, rot, origin, scale, SpriteEffects.None, 0f);
                sb.Draw(tex, pos + new Vector2(split, 0f), frame, new Color(50, 230, 255, 0) * 0.5f * alpha, rot, origin, scale, SpriteEffects.None, 0f);
            }
            sb.Draw(tex, pos, frame, c, rot, origin, scale, SpriteEffects.None, 0f);

            if (Guarded)
            {
                // 보호막: 금빛 테두리가 몸을 따라 흐르고, 풀리기 1초 전부터 빠르게 깜빡임
                float glow = guard < 60 ? (guard / 6 % 2 == 0 ? 0.75f : 0.15f)
                    : 0.45f + 0.25f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 5f - index * 0.45f);
                Color gold = new Color(255, 200, 80, 0) * glow * Math.Max(alpha, 0.45f);
                for (int i = 0; i < 4; i++)
                    sb.Draw(tex, pos + (MathHelper.PiOver2 * i).ToRotationVector2() * 4f, frame, gold, rot, origin, scale, SpriteEffects.None, 0f);
            }
        }
    }

    // 우로보로스의 몸 마디. ai[0] = 몇 번째 마디인지, ai[1] = 머리의 번호
    public class OuroborosBody : ModNPC
    {
        public override string Texture => "fisola/Content/Hallucination/Ouro/OuroborosBody";
        internal const int Frames = 4, TailFrame = 3;   // 0·1 등뼈, 2 눈, 3 꼬리 끝
        internal const float TailScale = 0.7f;           // 꼬리 끝의 크기
        const int TailTaper = 7;       // 꼬리 쪽에서 점점 가늘어지는 마디 수
        const float PierceTaken = 0.5f;   // 여러 마디를 한꺼번에 꿰뚫는 공격은 마디마다 절반만

        int Index => (int)NPC.ai[0];
        int orphan;

        Ouroboros Head
        {
            get
            {
                int i = (int)NPC.ai[1];
                if (i < 0 || i >= Main.maxNPCs || !Main.npc[i].active)
                    return null;
                return Main.npc[i].ModNPC as Ouroboros;
            }
        }

        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[Type] = Frames;
            NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, new NPCID.Sets.NPCBestiaryDrawModifiers() { Hide = true });
            NPCID.Sets.RespawnEnemyID[Type] = ModContent.NPCType<Ouroboros>();
            Ouroboros.ImmuneTo(Type);
        }

        public override void SetDefaults()
        {
            NPC.width = 44;
            NPC.height = 44;
            NPC.damage = Ouroboros.BodyDamage;
            NPC.defense = 80;
            NPC.lifeMax = Ouroboros.LifeMax;
            NPC.knockBackResist = 0f;
            NPC.noGravity = true;
            NPC.noTileCollide = true;
            NPC.lavaImmune = true;
            NPC.npcSlots = 0f;
            NPC.aiStyle = -1;
            NPC.dontCountMe = true;
            NPC.HitSound = SoundID.NPCHit2;
            NPC.DeathSound = null;
        }

        public override void ModifyTypeName(ref string typeName)
        {
            if (L.Has("boss.ouro"))
                typeName = L.T("boss.ouro");
        }

        public override bool CheckActive() => false;   // 멀리 있어도 혼자 사라지지 않음
        public override bool? DrawHealthBar(byte hbPosition, ref float scale, ref Vector2 position) => false;
        public override bool CanHitPlayer(Player target, ref int cooldownSlot) => Head?.SegmentSolid(Index) == true;

        public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers) => Head?.CapHit(ref modifiers);

        public override void ModifyHitByProjectile(Projectile projectile, ref NPC.HitModifiers modifiers)
        {
            bool minion = projectile.minion || projectile.sentry || ProjectileID.Sets.MinionShot[projectile.type] || ProjectileID.Sets.SentryShot[projectile.type];
            if (!minion && projectile.penetrate != 1)
                modifiers.FinalDamage *= PierceTaken;
        }

        public override void AI()
        {
            Ouroboros head = Head;
            if (head == null)
            {
                // 머리가 쓰러지면 함께 부서짐 (접속 직후에는 머리 정보가 조금 늦게 올 수 있어 잠깐 기다림)
                NPC.velocity = Vector2.Zero;
                if (Main.netMode == NetmodeID.MultiplayerClient && ++orphan < 30)
                    return;
                Shatter();
                NPC.life = 0;
                NPC.active = false;
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.SyncNPC, number: NPC.whoAmI);
                return;
            }
            orphan = 0;
            NPC.realLife = head.NPC.whoAmI;
            NPC.lifeMax = head.NPC.lifeMax;
            NPC.life = head.NPC.life;
            NPC.target = head.NPC.target;
            NPC.dontTakeDamage = head.NPC.dontTakeDamage;
            NPC.velocity = head.SegmentCenter(Index) - NPC.Center;
            NPC.rotation = head.SegmentRotation(Index);
        }

        void Shatter()
        {
            if (Main.netMode == NetmodeID.Server)
                return;
            for (int i = 0; i < 8; i++)
            {
                Dust d = Dust.NewDustDirect(NPC.position, NPC.width, NPC.height, i % 2 == 0 ? DustID.Bone : DustID.GemDiamond,
                    Main.rand.NextFloat(-5f, 5f), Main.rand.NextFloat(-5f, 5f), 0, default, 1.5f);
                d.noGravity = i % 2 == 1;
            }
        }

        public override bool PreDraw(SpriteBatch sb, Vector2 screenPos, Color drawColor)
        {
            Ouroboros head = Head;
            if (head == null)
                return false;
            Texture2D tex = TextureAssets.Npc[Type].Value;
            int fromTail = Ouroboros.Segments - 1 - Index;
            int kind = fromTail == 0 ? TailFrame : Index % 5 == 2 ? 2 : Index % 2;
            float scale = fromTail < TailTaper ? TailScale + (1f - TailScale) * fromTail / TailTaper : 1f;
            Rectangle frame = tex.Frame(1, Frames, 0, kind);
            head.Draw(sb, tex, frame, NPC.Center - screenPos, NPC.rotation, drawColor, scale, Index, head.SegmentSolid(Index));

            // 눈 마디: 눈동자가 플레이어를 따라봄
            if (kind == 2)
            {
                Vector2 look = (Main.LocalPlayer.Center - NPC.Center).SafeNormalize(Vector2.Zero) * 4f * scale;
                Texture2D px = TextureAssets.MagicPixel.Value;
                float a = 1f - head.Ghost * 0.8f;
                Rectangle one = new Rectangle(0, 0, 1, 1);
                Vector2 at = NPC.Center - screenPos + look;
                sb.Draw(px, at, one, new Color(20, 8, 16) * a, 0f, new Vector2(0.5f), 8f * scale, SpriteEffects.None, 0f);
                sb.Draw(px, at + new Vector2(-2f, -2f) * scale, one, new Color(255, 250, 220) * a, 0f, new Vector2(0.5f), 2f * scale, SpriteEffects.None, 0f);
            }
            return false;
        }
    }
}
