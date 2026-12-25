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
using fisola.Content.Hallucination.Ouro;
using fisola.Content.Locale;
using fisola.Content.Net;

namespace fisola.Content.Hallucination.Sea
{
    // ================================================================
    //  정보의 바다 보스 둘(아스모데이우스, 알트린데)이 함께 쓰는 뼈대
    //   소환, 멀티 체력, 페이즈 전환, 쓰러지는 연출, 부위별 그림 그리기
    //   체력이 절반에 닿으면 반드시 전환 연출을 거침 (한 번에 큰 피해를 줘도 건너뛸 수 없음)
    // ================================================================
    public abstract class SeaBoss : ModNPC
    {
        public const string Dir = "fisola/Content/Hallucination/Sea/";
        const float Phase2At = 0.5f;

        // ai[0] 지금 하는 일, ai[1] 타이머, ai[2] 공격 순서, ai[3] 공격 안에서의 단계
        public ref float State => ref NPC.ai[0];
        public ref float Timer => ref NPC.ai[1];
        protected ref float Cycle => ref NPC.ai[2];
        protected ref float Step => ref NPC.ai[3];

        // 두 보스가 함께 쓰는 상태 번호. 공격은 10부터
        protected const int Intro = 0, Transition = 1, Defeat = 2;

        protected bool phase2;
        protected float aim;            // 공격이 겨눈 각도 (멀티에서 함께 맞춤)
        protected Vector2 spot;         // 공격이 기억해 둔 자리 (멀티에서 함께 맞춤)
        protected int count;            // 이번 공격에서 몇 번째인지
        protected float fade;           // 0이면 안 보임, 1이면 다 보임
        bool announced, finished;

        public bool Phase2 => phase2;
        public bool Fading => (int)State == Defeat;

        protected static bool Server => Main.netMode != NetmodeID.MultiplayerClient;
        protected static bool Expert => Main.expertMode;
        protected Player Target => Main.player[NPC.target];

        // ---- 보스마다 정하는 것 ----
        protected abstract string NameKey { get; }
        protected abstract int[] Order1 { get; }
        protected abstract int[] Order2 { get; }
        protected abstract int IntroTicks { get; }
        protected abstract int TransitionTicks { get; }
        protected abstract int DefeatTicks { get; }
        protected abstract int ProjDamage { get; }
        protected abstract string MusicPath { get; }         // 이 이름의 음악 파일이 있으면 자동으로 사용
        protected abstract int SpareMusic { get; }           // 음악 파일이 없을 때의 게임 기본 음악
        protected abstract void Act();
        protected abstract void Pose();                      // 몸의 자세 계산 (서버에서는 부르지 않음)
        protected abstract Rig Assemble();                   // 그릴 목록 만들기
        protected abstract void MarkDowned();

        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[Type] = 1;
            NPCID.Sets.MPAllowedEnemies[Type] = true;
            NPCID.Sets.MustAlwaysDraw[Type] = true;
            NPCID.Sets.BossBestiaryPriority.Add(Type);
            NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, new NPCID.Sets.NPCBestiaryDrawModifiers() { Hide = true });
            Ouroboros.ImmuneTo(Type);
        }

        protected void Common(int life, int defense, int contact)
        {
            NPC.lifeMax = life;
            NPC.defense = defense;
            NPC.damage = contact;
            NPC.knockBackResist = 0f;
            NPC.boss = true;
            NPC.noGravity = true;
            NPC.noTileCollide = true;
            NPC.lavaImmune = true;
            NPC.npcSlots = 20f;
            NPC.aiStyle = -1;
            NPC.value = Item.buyPrice(gold: 50);
            NPC.DeathSound = null;
            SceneEffectPriority = SceneEffectPriority.BossHigh;
            PickMusic();
        }

        void PickMusic()
        {
            if (!Main.dedServ)
                Music = MusicLoader.MusicExists(Mod, MusicPath) ? MusicLoader.GetMusicSlot(Mod, MusicPath) : SpareMusic;
        }

        public override void OnSpawn(IEntitySource source) => BossLife.ApplyOnSpawn(NPC);

        public override void ModifyTypeName(ref string typeName)
        {
            if (L.Has(NameKey))
                typeName = L.T(NameKey);
        }

        public override void BossLoot(ref int potionType) => potionType = ItemID.SuperHealingPotion;
        public override void OnKill() => MarkDowned();
        public override void BossHeadRotation(ref float rotation) => rotation = 0f;

        // ================= 소환 (클라이언트에서 부르면 서버에 부탁) =================
        // from: 보스가 나타날 자리 (비워 두면 평소처럼 하늘이나 옆에서)
        public static void Summon(Player player, bool altlinde, Vector2 from = default)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
            {
                ModPacket p = FisolaNet.Packet(FisolaNet.CallSeaBoss);
                p.Write(altlinde);
                p.WriteVector2(from);
                p.Send();
                return;
            }
            int type = altlinde ? ModContent.NPCType<AltlindeBoss>() : ModContent.NPCType<AsmodeiusBoss>();
            if (!player.active || player.dead || AnyAlive())
                return;
            Vector2 at = player.Center + (altlinde ? new Vector2(player.direction * 760f, -420f) : new Vector2(0f, -760f));
            if (from != default && Vector2.Distance(from, player.Center) < 2500f)
                at = from;
            int i = NPC.NewNPC(player.GetSource_FromThis(), (int)at.X, (int)at.Y, type, Target: player.whoAmI);
            if (from != default && i < Main.maxNPCs)
                Main.npc[i].Center = at;
            if (Main.netMode == NetmodeID.Server && i < Main.maxNPCs)
                NetMessage.SendData(MessageID.SyncNPC, number: i);
        }

        public static bool AnyAlive() =>
            NPC.AnyNPCs(ModContent.NPCType<AsmodeiusBoss>()) || NPC.AnyNPCs(ModContent.NPCType<AltlindeBoss>());

        // ================= 체력 =================
        int LifeFloor => phase2 ? 0 : (int)(NPC.lifeMax * Phase2At);

        public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
        {
            modifiers.ModifyHitInfo += (ref NPC.HitInfo info) =>
            {
                if (phase2)
                    return;
                info.InstantKill = false;
                info.Damage = Math.Min(info.Damage, Math.Max(1, NPC.life - LifeFloor));
            };
        }

        void HoldLife()
        {
            if (phase2 || NPC.life >= LifeFloor)
                return;
            NPC.life = LifeFloor;
            NPC.netUpdate = true;
        }

        // 체력이 다하면 바로 사라지지 않고, 쓰러지는 연출이 끝난 뒤에 처치됨
        public override bool CheckDead()
        {
            if (finished || !Server && Fading)
                return true;
            NPC.life = Math.Max(1, LifeFloor);
            NPC.dontTakeDamage = true;
            if (Server && phase2 && !Fading)
                Enter(Defeat);
            return false;
        }

        // ================= AI =================
        public override void AI()
        {
            PickMusic();
            if (!announced && !Main.dedServ)
            {
                announced = true;
                FText.Chat(L.F("msg.ouroAwake", L.T(NameKey)), new Color(175, 75, 255));
            }

            if (NPC.target < 0 || NPC.target >= Main.maxPlayers || !Target.active || Target.dead)
                NPC.TargetClosest(false);
            bool alone = !Target.active || Target.dead || Vector2.Distance(Target.Center, NPC.Center) > 7000f;
            if (alone && !Fading)
            {
                // 상대가 없으면 흐려지며 하늘로 사라짐
                NPC.dontTakeDamage = true;
                fade = Math.Max(0f, fade - 0.02f);
                NPC.velocity = Vector2.Lerp(NPC.velocity, new Vector2(0f, -22f), 0.04f);
                NPC.EncourageDespawn(60);
                if (!Main.dedServ)
                    Pose();
                return;
            }

            HoldLife();
            Timer++;
            NPC.dontTakeDamage = (int)State <= Defeat;
            if ((int)State != Intro && !Fading)
                fade = Math.Min(1f, fade + 0.05f);
            Act();
            if (!Main.dedServ)
                Pose();
        }

        protected void Enter(int next)
        {
            State = next;
            Timer = 0;
            Step = 0;
            count = 0;
            if (!Fading)
                NPC.TargetClosest(false);
            NPC.netUpdate = true;
        }

        protected void NextAttack()
        {
            if (!phase2 && NPC.life <= LifeFloor + 1)
            {
                Enter(Transition);
                return;
            }
            Cycle++;
            int[] order = phase2 ? Order2 : Order1;
            Enter(order[(int)Cycle % order.Length]);
        }

        // 체력이 절반에 닿으면 하던 공격을 끊고 전환
        protected bool CheckTransition()
        {
            if (phase2 || NPC.life > LifeFloor + 1)
                return false;
            Enter(Transition);
            return true;
        }

        protected void BeginPhase2()
        {
            phase2 = true;
            Cycle = 0;
            Enter(Order2[0]);
        }

        protected void NextStep(int step)
        {
            Step = step;
            Timer = 0;
            NPC.netUpdate = true;
        }

        protected void Finish()
        {
            finished = true;
            NPC.dontTakeDamage = false;
            if (Server)
                NPC.StrikeInstantKill();
        }

        protected void Steer(Vector2 dest, float maxSpeed, float lerp = 0.08f)
        {
            dest.Y = Math.Max(dest.Y, 760f);     // 화면에 보이지 않는 월드 꼭대기로는 올라가지 않음
            Vector2 diff = dest - NPC.Center;
            float d = diff.Length();
            Vector2 want = d < 1f ? Vector2.Zero : diff / d * Math.Min(maxSpeed, d / 7f);
            NPC.velocity = Vector2.Lerp(NPC.velocity, want, lerp);
        }

        // 탄 하나 쏘기 (서버 / 싱글에서만)
        protected int Shoot<T>(Vector2 pos, Vector2 vel, float ai0 = 0f, float ai1 = 0f, float ai2 = 0f, float power = 1f) where T : ModProjectile =>
            Server ? Projectile.NewProjectile(NPC.GetSource_FromAI(), pos, vel, ModContent.ProjectileType<T>(), (int)(ProjDamage * power), 0f, Main.myPlayer, ai0, ai1, ai2) : -1;

        // ================= 멀티 =================
        public override void SendExtraAI(BinaryWriter w)
        {
            BossLife.Send(NPC, w);
            w.Write(phase2);
            w.Write(aim);
            w.WriteVector2(spot);
            w.Write((byte)count);
        }

        public override void ReceiveExtraAI(BinaryReader r)
        {
            BossLife.Receive(NPC, r);
            phase2 = r.ReadBoolean();
            aim = r.ReadSingle();
            spot = r.ReadVector2();
            count = r.ReadByte();
        }

        // ================= 그리기 =================
        static readonly Dictionary<string, Asset<Texture2D>> textures = new Dictionary<string, Asset<Texture2D>>();

        public static Texture2D Tex(string name)
        {
            if (!textures.TryGetValue(name, out Asset<Texture2D> a))
                textures[name] = a = ModContent.Request<Texture2D>(Dir + name, AssetRequestMode.ImmediateLoad);
            return a.Value;
        }

        public override void Unload() => textures.Clear();

        internal static void DrawRig(SpriteBatch sb, Rig rig, Vector2 screenPos, Color light, float alpha, Vector2 shift = default, bool ghost = false, Color? ghostColor = null)
        {
            Color baseColor = Color.Lerp(light, Color.White, 0.72f);
            foreach (RigPart p in rig.Parts)
            {
                if (p.Alpha <= 0f || ghost && p.Glow)
                    continue;
                Texture2D tex = Tex(p.Tex);
                Rectangle frame = tex.Frame(1, p.Frames, 0, p.Frame);
                Vector2 origin = p.Origin;
                SpriteEffects fx = SpriteEffects.None;
                if (p.FlipX) { fx |= SpriteEffects.FlipHorizontally; origin.X = frame.Width - origin.X; }
                if (p.FlipY) { fx |= SpriteEffects.FlipVertically; origin.Y = frame.Height - origin.Y; }
                Color c;
                if (ghost || p.Glow)
                {
                    c = ghost ? ghostColor ?? Color.White : p.Tint;
                    c.A = 0;
                    c *= p.Alpha * alpha;
                }
                else
                    c = baseColor.MultiplyRGB(p.Tint) * (p.Alpha * alpha);
                sb.Draw(tex, p.Pos + shift - screenPos, frame, c, p.Rot, origin, p.Scale, fx, 0f);
            }
        }

        public override bool PreDraw(SpriteBatch sb, Vector2 screenPos, Color drawColor)
        {
            if (fade <= 0f)
                return false;
            Rig rig = Assemble();
            DrawBehind(sb, rig, screenPos, drawColor);
            DrawRig(sb, rig, screenPos, drawColor, fade);
            return false;
        }

        protected virtual void DrawBehind(SpriteBatch sb, Rig rig, Vector2 screenPos, Color drawColor) { }

        protected static void Burst(Vector2 at, int dust, int amount, float speed, float scale)
        {
            if (Main.dedServ)
                return;
            for (int i = 0; i < amount; i++)
            {
                Dust d = Dust.NewDustPerfect(at, dust, Main.rand.NextVector2Circular(speed, speed), 0, default, scale);
                d.noGravity = true;
            }
        }
    }

    // 싸우는 동안 하늘빛이 바뀜: 아스모데이우스는 깊은 바다처럼 어둡게, 알트린데는 붉게
    public class SeaSky : ModSystem
    {
        static float dark, red;

        public override void OnWorldUnload() => dark = red = 0f;

        public override void PostUpdateEverything()
        {
            if (Main.dedServ)
                return;
            float wantDark = 0f, wantRed = 0f;
            foreach (NPC n in Main.ActiveNPCs)
            {
                if (n.ModNPC is not SeaBoss b || b.Fading)
                    continue;
                if (b is AsmodeiusBoss) wantDark = b.Phase2 ? 0.82f : 0.5f;
                else wantRed = b.Phase2 ? 0.8f : 0.4f;
            }
            if (SeaSiege.Active)
                wantRed = Math.Max(wantRed, 0.35f);
            dark = MathHelper.Lerp(dark, wantDark, 0.02f);
            red = MathHelper.Lerp(red, wantRed, 0.02f);
        }

        public override void ModifySunLightColor(ref Color tileColor, ref Color backgroundColor)
        {
            if (dark > 0.01f)
            {
                backgroundColor = Color.Lerp(backgroundColor, new Color(26, 14, 58), dark);
                tileColor = Color.Lerp(tileColor, new Color(96, 78, 150), dark * 0.7f);
            }
            if (red > 0.01f)
            {
                backgroundColor = Color.Lerp(backgroundColor, new Color(120, 26, 22), red);
                tileColor = Color.Lerp(tileColor, new Color(190, 104, 84), red * 0.7f);
            }
        }
    }
}
