using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using fisola.Content.Dialogue;
using fisola.Content.Locale;
using fisola.Content.NPCs;

namespace fisola.Content.Hallucination.Sea
{
    // ================================================================
    //  서 있는 아스모데이우스와 알트린데
    //   - 스폰의 피솔라 곁(보스전 전)과 할루 곁(함께하게 된 뒤)에 나타남
    //   - 멀티: NPC는 월드에 하나씩 있고, 각자의 퀘스트 진행도에 따라 보이거나 보이지 않음
    //  우클릭 대화는 SeaTalk.cs에 있습니다.
    // ================================================================
    public abstract class SeaFriend : ModNPC, ITalkNpc
    {
        const float DrawScale = 0.9f;      // 할루와 같은 도트 크기
        const float FadeSpeed = 0.05f;

        public abstract string Speaker { get; }
        public abstract bool VisibleTo(Player player);
        public virtual bool TalksTo(Player player) => VisibleTo(player);   // 지금 할 말이 있는지 (없으면 대화 안내도 숨김)
        public abstract Vector2? Home();                  // 발밑 가운데. null이면 지금은 있을 곳이 없음 (서버 / 싱글)
        protected abstract string NameKey { get; }
        protected abstract Color Glow { get; }

        ref float Shown => ref NPC.localAI[0];            // 0 안 보임 ~ 1 다 보임 (내 화면에서만)

        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[Type] = 1;
            NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, new NPCID.Sets.NPCBestiaryDrawModifiers() { Hide = true });
        }

        public override void SetDefaults()
        {
            NPC.width = 40;
            NPC.height = 50;
            NPC.aiStyle = -1;
            NPC.damage = 0;
            NPC.defense = 0;
            NPC.lifeMax = 250;
            NPC.friendly = true;
            NPC.dontTakeDamage = true;
            NPC.immortal = true;
            NPC.lavaImmune = true;
            NPC.knockBackResist = 0f;
            NPC.noGravity = true;
            NPC.noTileCollide = true;
            NPC.dontCountMe = true;
            NPC.ShowNameOnHover = false;
        }

        public override void ModifyTypeName(ref string typeName)
        {
            if (L.Has(NameKey))
                typeName = L.T(NameKey);
        }

        public override float SpawnChance(NPCSpawnInfo spawnInfo) => 0f;

        public override void AI()
        {
            NPC.velocity = Vector2.Zero;
            NPC.timeLeft = NPC.activeTime;
            if (Main.netMode == NetmodeID.Server)
                return;
            bool visible = VisibleTo(Main.LocalPlayer);
            NPC.ShowNameOnHover = visible;
            Shown = MathHelper.Clamp(Shown + (visible ? FadeSpeed : -FadeSpeed), 0f, 1f);
            Lighting.AddLight(NPC.Center, Glow.ToVector3() * 0.35f * Shown);
        }

        public override bool PreDraw(SpriteBatch sb, Vector2 screenPos, Color drawColor)
        {
            if (Shown <= 0f)
                return false;
            Texture2D tex = TextureAssets.Npc[Type].Value;
            float t = Main.GlobalTimeWrappedHourly;
            Vector2 origin = new Vector2(tex.Width / 2f, tex.Height);
            Vector2 pos = NPC.Bottom - screenPos + new Vector2(0f, 2f);
            sb.Draw(tex, pos, null, Color.Lerp(drawColor, Color.White, 0.35f) * Shown, 0f, origin, DrawScale, SpriteEffects.None, 0f);
            float breath = 0.5f + 0.5f * (float)Math.Sin(t * 2f);
            sb.Draw(tex, pos, null, new Color(Glow.R, Glow.G, Glow.B, 0) * (0.22f * breath * Shown), 0f, origin, DrawScale, SpriteEffects.None, 0f);

            Player p = Main.LocalPlayer;
            if (TalksTo(p) && !DialogueManager.Active && Vector2.Distance(p.Center, NPC.Center) <= DialogueManager.TalkRange)
            {
                float hint = (float)Math.Sin(Main.GameUpdateCount * 0.08f) * 3f;
                Vector2 at = pos + new Vector2(0f, -tex.Height * DrawScale - 8f + hint);
                FText.DrawBorderString(sb, L.T("npc.talk"), at, Color.Lerp(Glow, Color.White, 0.5f), 0.9f, 0.5f, 1f);
            }
            return false;
        }
    }

    // 보스전 전: 스폰의 피솔라 곁
    [LegacyName("AsmodeusVisitor")]   // 예전 이름 (저장된 기록을 알아보기 위함)
    public class AsmodeiusVisitor : SeaFriend
    {
        const int SideTiles = 6;       // 피솔라에게서 떨어진 거리 (칸). 자리가 막혀 있으면 반대쪽

        public override string Texture => "fisola/Content/Hallucination/NPCs/AsmodeiusNpc";
        public override string Speaker => DialogueEntry.Asmo;
        protected override string NameKey => "boss.asmo";
        protected override Color Glow => new Color(190, 140, 255);
        public override bool VisibleTo(Player player) => SeaQuest.VisitorHere(player);

        public override Vector2? Home()
        {
            if (SleeperSystem.Home is not Point girl)
                return null;
            foreach (int side in new[] { SideTiles, -SideTiles, SideTiles - 2, 2 - SideTiles })
                if (Floor(girl.X + side, girl.Y) is int y)
                    return new Vector2((girl.X + side) * 16 + 8, y * 16);
            return new Vector2((girl.X + SideTiles) * 16 + 8, girl.Y * 16);
        }

        // 피솔라가 있는 높이의 위아래 8칸 안에서, 서 있을 자리가 있는 바닥을 찾음
        static int? Floor(int x, int from)
        {
            for (int d = 0; d <= 8; d++)
                foreach (int y in new[] { from - d, from + d })
                    if (WorldGen.InWorld(x, y, 10) && Stands(x, y) && Clear(x, y - 1) && Clear(x, y - 2) && Clear(x, y - 3))
                        return y;
            return null;
        }

        static bool Stands(int x, int y)
        {
            Tile t = Main.tile[x, y];
            return t.HasUnactuatedTile && (Main.tileSolid[t.TileType] || Main.tileSolidTop[t.TileType]);
        }

        static bool Clear(int x, int y) => !WorldGen.SolidTile(x, y);
    }

    // 함께하게 된 뒤: 할루 곁
    public abstract class SeaResident : SeaFriend
    {
        protected abstract float Side { get; }            // 할루에게서 떨어진 거리 (픽셀)
        public override Vector2? Home() => HalluWorld.Generated ? HalluWorld.HaluHome + new Vector2(Side, 0f) : null;
    }

    [LegacyName("AsmodeusResident")]   // 예전 이름 (저장된 기록을 알아보기 위함)
    public class AsmodeiusResident : SeaResident
    {
        public override string Texture => "fisola/Content/Hallucination/NPCs/AsmodeiusNpc";
        public override string Speaker => DialogueEntry.Asmo;
        protected override string NameKey => "boss.asmo";
        protected override Color Glow => new Color(190, 140, 255);
        protected override float Side => 84f;
        public override bool VisibleTo(Player player) => SeaQuest.AsmoLivesHere(player);
        public override bool TalksTo(Player player) => SeaQuest.AsmoTalks(player);
    }

    public class AltlindeResident : SeaResident
    {
        public override string Texture => "fisola/Content/Hallucination/NPCs/AltlindeNpc";
        public override string Speaker => DialogueEntry.Alt;
        protected override string NameKey => "boss.alt";
        protected override Color Glow => new Color(255, 140, 90);
        protected override float Side => -84f;
        public override bool VisibleTo(Player player) => SeaQuest.AltLivesHere(player);
        public override bool TalksTo(Player player) => SeaQuest.AltTalks(player);
    }

    // 세 NPC를 제자리에 세워 둠 (서버 / 싱글, 1초마다)
    public class SeaFriendSystem : ModSystem
    {
        public override void PostUpdateWorld()
        {
            if (Main.netMode == NetmodeID.MultiplayerClient || Main.GameUpdateCount % 60 != 30 || !AnyPlayer())
                return;
            Keep(ModContent.GetInstance<AsmodeiusVisitor>());
            Keep(ModContent.GetInstance<AsmodeiusResident>());
            Keep(ModContent.GetInstance<AltlindeResident>());
        }

        static bool AnyPlayer()
        {
            foreach (Player _ in Main.ActivePlayers)
                return true;
            return false;
        }

        static void Keep(SeaFriend kind)
        {
            // 싱글: 내가 볼 수 있을 때만 존재 / 멀티: 보이는 사람이 저마다 다르므로 항상 존재하고 각자의 화면에서 숨김
            Vector2? home = Main.netMode == NetmodeID.Server || kind.VisibleTo(Main.LocalPlayer) ? kind.Home() : null;
            int i = NPC.FindFirstNPC(kind.Type);
            if (i < 0)
            {
                if (home is Vector2 at)
                {
                    i = NPC.NewNPC(new EntitySource_WorldGen(), (int)at.X, (int)at.Y, kind.Type);
                    if (i < Main.maxNPCs)
                        Main.npc[i].netUpdate = true;
                }
                return;
            }

            NPC npc = Main.npc[i];
            if (home is not Vector2 want)
                npc.active = false;
            else if (Vector2.Distance(npc.Bottom, want) > 2f)
                npc.Bottom = want;              // 땅이 바뀌었으면 새 자리로
            else
                return;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.SyncNPC, number: i);
        }
    }
}
