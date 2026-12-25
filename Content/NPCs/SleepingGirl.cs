using System;
using fisola.Content.Locale;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using fisola.Content.Dialogue;
using fisola.Content.Hud;

namespace fisola.Content.NPCs
{
    // ================================================================
    //  피솔라: 스폰 지점에서 처음 만나는 주민 NPC
    //   - 다른 주민처럼 걸어 다니고, 빈집이 있으면 입주함 (집 메뉴에서 직접 옮길 수도 있음)
    //   - 밤에 가만히 서 있으면 잠듦
    //   - 우클릭하면 이 모드의 대화 / HUD가 열림 (게임 기본 대화창은 쓰지 않음)
    //  클래스 이름은 예전 그대로 둠 (다른 파일과 번역이 이 이름을 씀)
    // ================================================================
    [AutoloadHead]
    public class SleepingGirl : ModNPC, ITalkNpc
    {
        public string Speaker => DialogueEntry.Fisola;
        public bool VisibleTo(Player player) => true;

        public override string Texture => "fisola/Content/NPCs/FisolaWalk";   // 머리 아이콘은 FisolaWalk_Head

        // ===== 조정하기 쉬운 숫자들 =====
        const float DrawScale = 1f;        // 그림 크기
        const float StepPixels = 6f;       // 이만큼 걸을 때마다 다음 걸음 그림으로
        const float StopRange = 56f;       // 플레이어가 이만큼 가까이 오면 멈춰서 바라봄 (픽셀)
        const int SleepAfter = 180;        // 밤에 이만큼 가만히 있으면 잠듦 (60 = 1초)
        const float RoamTiles = 20f;       // 집이 없을 때 처음 자리에서 이만큼까지만 돌아다님 (칸)
        const int DaySitTicks = 600;       // 낮에 의자에 앉아 있는 가장 긴 시간
        const float BedTiles = 1.5f;       // 밤에 처음 자리에서 이만큼 안으로 돌아오면 잠 (칸)
        const double LateNight = 7200;     // 밤이 이만큼 지나면 돌아가지 못했어도 잠 (60 = 게임 시간 1분)
        const float SeatHeight = 10f;      // 의자에 앉았을 때 그림을 올리는 높이

        // ===== 그림 순서 (위에서 아래로) =====
        const int Stand = 0, Walk = 1, WalkFrames = 6, Sit = 7, Sleep = 8, FrameCount = 9;

        // 바닐라 주민 AI가 ai[0]에 적는 상태
        const float StateIdle = 0f, StateWalk = 1f, StateSit = 5f;

        int stillTicks;      // 밤에 가만히 있은 시간 (내 화면에서만)
        int frame;

        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[Type] = FrameCount;
            NPCID.Sets.NoTownNPCHappiness[Type] = true;   // 상점이 없으므로 행복도도 없음
            NPCID.Sets.SpecificDebuffImmunity[Type][BuffID.Shimmer] = true;

            // 도감에 표시하지 않음
            NPCID.Sets.NPCBestiaryDrawModifiers drawModifiers = new NPCID.Sets.NPCBestiaryDrawModifiers() { Hide = true };
            NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, drawModifiers);
        }

        public override void SetDefaults()
        {
            NPC.townNPC = true;
            NPC.friendly = true;
            NPC.width = 18;             // 바닐라 주민과 같은 크기 (문을 지나다닐 수 있게)
            NPC.height = 40;
            NPC.aiStyle = NPCAIStyleID.Passive;
            NPC.damage = 0;
            NPC.defense = 0;
            NPC.lifeMax = 250;
            NPC.dontTakeDamage = true;
            NPC.immortal = true;
            NPC.lavaImmune = true;
            NPC.knockBackResist = 0f;
        }

        public override void ModifyTypeName(ref string typeName)
        {
            if (L.Has("npc.fisola"))
                typeName = L.T("npc.fisola");
        }

        public override float SpawnChance(NPCSpawnInfo spawnInfo) => 0f;      // SleeperSystem이 직접 소환
        public override bool CanTownNPCSpawn(int numTownNPCs) => false;       // 이미 있는 피솔라가 입주할 뿐, 새로 오지는 않음
        public override bool CanChat() => false;                              // 게임 기본 대화창 대신 DialogueManager가 우클릭을 처리
        public override bool UsesPartyHat() => false;
        public override bool CanGoToStatue(bool toKingStatue) => !toKingStatue;

        // 집이 없는 밤: 처음 자리로 돌아가서 잠 (길이 막혀 늦어지면 그 자리에서). 자는 동안에는 바닐라 AI를 쉬게 함
        public override bool PreAI()
        {
            if (Main.dayTime || !NPC.homeless || NPC.velocity.Y != 0f || (NPC.ai[0] != StateIdle && NPC.ai[0] != StateWalk))
                return true;
            float away = NPC.Center.X - (NPC.homeTileX * 16f + 8f);
            if (Math.Abs(away) > BedTiles * 16f && Main.time < LateNight)
                return true;
            Rest(60);
            return false;
        }

        // 바닐라 주민 AI 다음에 실행
        public override void AI()
        {
            // 낮에는 의자에 오래 앉아 있지 않고 곧 일어나 돌아다님
            if (NPC.ai[0] == StateSit && Main.dayTime && NPC.ai[1] > DaySitTicks && Main.netMode != NetmodeID.MultiplayerClient)
            {
                NPC.ai[1] = DaySitTicks;
                NPC.netUpdate = true;
            }

            if (NPC.velocity.Y != 0f || (NPC.ai[0] != StateIdle && NPC.ai[0] != StateWalk))
                return;

            // 말을 걸 수 있게 멈춰서 바라봄
            if (Nearest() is Player near)
            {
                NPC.direction = near.Center.X < NPC.Center.X ? -1 : 1;
                Rest(60);
                return;
            }

            // 집이 없을 때: 처음 자리 근처만 돌아다님
            if (!NPC.homeless)
                return;
            float away = NPC.Center.X - (NPC.homeTileX * 16f + 8f);
            if (NPC.ai[0] == StateWalk && Math.Abs(away) > RoamTiles * 16f && Math.Sign(away) == NPC.direction)
            {
                NPC.direction = -NPC.direction;
                Rest(120);
            }
        }

        // 걸음을 멈추고 적어도 ticks만큼 서 있음 (상태를 바꾸는 건 서버 / 싱글)
        void Rest(int ticks)
        {
            NPC.velocity.X = 0f;
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;
            if (NPC.ai[0] == StateWalk)
            {
                NPC.ai[0] = StateIdle;
                NPC.ai[2] = 0f;
                NPC.netUpdate = true;
            }
            NPC.ai[1] = Math.Max(NPC.ai[1], ticks);
        }

        Player Nearest()
        {
            Player best = null;
            float bestAt = StopRange;
            foreach (Player p in Main.ActivePlayers)
            {
                float d = Vector2.Distance(p.Center, NPC.Center);
                if (!p.dead && !p.ghost && d <= bestAt)
                {
                    best = p;
                    bestAt = d;
                }
            }
            return best;
        }

        public override void FindFrame(int frameHeight)
        {
            bool moving = Math.Abs(NPC.velocity.X) > 0.1f;
            bool airborne = NPC.velocity.Y != 0f;
            if (!airborne)
                NPC.spriteDirection = NPC.direction;
            stillTicks = moving || airborne || Main.dayTime ? 0 : Math.Min(stillTicks + 1, SleepAfter);

            if (NPC.ai[0] == StateSit && !airborne)
                frame = Sit;
            else if (airborne)
                frame = Walk + 1;
            else if (moving)
            {
                NPC.frameCounter = (NPC.frameCounter + Math.Abs(NPC.velocity.X) / StepPixels) % WalkFrames;
                frame = Walk + (int)NPC.frameCounter;
            }
            else
            {
                NPC.frameCounter = 0;
                frame = stillTicks >= SleepAfter ? Sleep : Stand;
            }
            NPC.frame = new Rectangle(0, frame * frameHeight, NPC.frame.Width, frameHeight);
        }

        public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        {
            Texture2D tex = TextureAssets.Npc[Type].Value;
            Rectangle src = tex.Frame(1, FrameCount, 0, frame);
            Vector2 origin = new Vector2(src.Width / 2f, src.Height - 2f);   // 발밑 (그림 아래에 2픽셀 여백이 있음)
            Vector2 pos = NPC.Bottom - screenPos + new Vector2(0f, NPC.gfxOffY + 2f - (frame == Sit ? SeatHeight : 0f));
            SpriteEffects flip = NPC.spriteDirection == -1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;   // 그림은 오른쪽을 봄
            spriteBatch.Draw(tex, pos.Floor(), src, NPC.GetAlpha(drawColor), 0f, origin, DrawScale, flip, 0f);

            // 가까이 가면 안내 문구 표시
            Player p = Main.LocalPlayer;
            if (!DialogueManager.Active && !p.GetModPlayer<FeedHudPlayer>().HudOpen && Vector2.Distance(p.Center, NPC.Center) <= DialogueManager.TalkRange)
            {
                float bob = (float)Math.Sin(Main.GameUpdateCount * 0.08f) * 3f;
                float top = frame == Sleep ? 38f : 54f;
                string hint = DialogueManager.HasTalk(p, Speaker) ? "npc.talk" : "npc.hud";   // 할 말이 없으면 HUD가 열림
                FText.DrawBorderString(spriteBatch, L.T(hint), pos + new Vector2(0f, -top * DrawScale - 8f + bob), Color.White, 0.9f, 0.5f, 1f);
            }

            return false; // 기본 그리기는 하지 않음
        }
    }
}
