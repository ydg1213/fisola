using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using fisola.Content.Dialogue;
using fisola.Content.Locale;

namespace fisola.Content.Hallucination
{
    // 동공 방에 있는 정보의 바다 소녀. 맞지 않고, 동공 방에서 천천히 떠다닙니다.
    // 우클릭하면 전용 대화창으로 대화합니다. (대사는 DialogueDatabase.cs의 Halu_ 항목)
    public class Halu : ModNPC, ITalkNpc
    {
        public string Speaker => DialogueEntry.Halu;
        // 결말에서 할루를 지운 플레이어에게는 복구 퀘스트를 마칠 때까지 보이지 않음
        public bool VisibleTo(Player player) => !Restore.RestoreQuest.HaluGoneFor(player);

        public override string Texture => "fisola/Content/Hallucination/NPCs/Halu";

        // ===== 조정하기 쉬운 숫자들 =====
        const float DrawHeight = 52f;     // 화면에 그려지는 높이 (픽셀)
        const float BobPixels = 4f;       // 위아래로 떠다니는 폭
        const float GlowAlpha = 0.35f;    // 몸이 숨 쉬듯 밝아지는 정도

        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[Type] = 1;
            NPCID.Sets.NPCBestiaryDrawModifiers drawModifiers = new NPCID.Sets.NPCBestiaryDrawModifiers() { Hide = true };
            NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, drawModifiers);
        }

        public override void SetDefaults()
        {
            NPC.width = 40;
            NPC.height = 44;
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
        }

        public override void AI()
        {
            NPC.velocity = Vector2.Zero;
            NPC.timeLeft = NPC.activeTime;
            Lighting.AddLight(NPC.Center, 0.10f, 0.30f, 0.36f);
            if (Main.netMode != NetmodeID.Server)
                NPC.ShowNameOnHover = VisibleTo(Main.LocalPlayer);   // 사라진 플레이어에게는 이름도 안 보임

            // 바이옴이 없는 월드라면 (다른 모드 등으로 소환된 경우) 조용히 사라짐
            if (Main.netMode != NetmodeID.MultiplayerClient && !HalluWorld.Generated)
            {
                NPC.active = false;
                if (Main.netMode == NetmodeID.Server)   // 접속한 사람들 화면에서도 지움
                    NetMessage.SendData(MessageID.SyncNPC, number: NPC.whoAmI);
            }
        }

        public override float SpawnChance(NPCSpawnInfo spawnInfo) => 0f;

        public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        {
            // 멀티: 결말에서 할루를 지운 플레이어에게는 보이지 않음 (복구 퀘스트를 마치면 다시 보임)
            if (!VisibleTo(Main.LocalPlayer))
                return false;
            Texture2D tex = TextureAssets.Npc[Type].Value;
            float t = Main.GlobalTimeWrappedHourly;
            float bob = (float)Math.Sin(t * 1.6f) * BobPixels;
            float scale = DrawHeight / tex.Height;
            Vector2 origin = new Vector2(tex.Width / 2f, tex.Height);
            Vector2 pos = NPC.Bottom - screenPos + new Vector2(0f, -6f + bob);

            // 스스로 빛나는 존재라 어두운 곳에서도 조금 보이게
            Color body = Color.Lerp(drawColor, Color.White, 0.35f);
            spriteBatch.Draw(tex, pos, null, body, 0f, origin, scale, SpriteEffects.None, 0f);

            float breath = 0.5f + 0.5f * (float)Math.Sin(t * 2.4f);
            spriteBatch.Draw(tex, pos, null, new Color(150, 240, 255, 0) * (GlowAlpha * breath), 0f, origin, scale * 1.02f, SpriteEffects.None, 0f);

            Player p = Main.LocalPlayer;
            if (!DialogueManager.Active && Vector2.Distance(p.Center, NPC.Center) <= DialogueManager.TalkRange)
            {
                float hint = (float)Math.Sin(Main.GameUpdateCount * 0.08f) * 3f;
                Vector2 textPos = NPC.Bottom - screenPos + new Vector2(0f, -DrawHeight - 12f + hint);
                FText.DrawBorderString(spriteBatch, L.T("npc.talk"), textPos, new Color(170, 240, 255), 0.9f, 0.5f, 1f);
            }
            return false;
        }
    }
}
