using fisola.Content.Locale;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using fisola.Content.Dialogue;

namespace fisola.Content.NPCs
{
    public class SleepingGirl : ModNPC
    {
        public override string Texture => "fisola/Content/NPCs/sleeping";

        // ===== 조정하기 쉬운 숫자들 =====
        const float DrawHeight = 44f;   // 화면에 그려지는 높이 (픽셀). 이미지가 너무 크거나 작으면 조정

        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[Type] = 1;

            // 도감에 표시하지 않음
            NPCID.Sets.NPCBestiaryDrawModifiers drawModifiers = new NPCID.Sets.NPCBestiaryDrawModifiers() { Hide = true };
            NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, drawModifiers);
        }

        public override void SetDefaults()
        {
            NPC.width = 44;
            NPC.height = 40;
            NPC.aiStyle = -1;
            NPC.damage = 0;
            NPC.defense = 0;
            NPC.lifeMax = 250;
            NPC.friendly = true;
            NPC.dontTakeDamage = true;
            NPC.immortal = true;
            NPC.lavaImmune = true;
            NPC.knockBackResist = 0f;
            NPC.noGravity = true;       // 땅 위에 생성해서 고정
            NPC.noTileCollide = true;
            NPC.dontCountMe = true;     // 일반 몬스터 수에 포함되지 않음
        }

        public override void AI()
        {
            NPC.velocity = Vector2.Zero;
            NPC.timeLeft = NPC.activeTime; // 멀어져도 사라지지 않게
        }

        // 몬스터 자연 스폰 방지 (SleeperSystem이 직접 소환)
        public override float SpawnChance(NPCSpawnInfo spawnInfo) => 0f;

        public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        {
            Texture2D tex = TextureAssets.Npc[Type].Value;
            float scale = DrawHeight / tex.Height;
            Vector2 origin = new Vector2(tex.Width / 2f, tex.Height);
            Vector2 pos = NPC.Bottom - screenPos + new Vector2(0f, 2f);

            spriteBatch.Draw(tex, pos, null, drawColor, 0f, origin, scale, SpriteEffects.None, 0f);

            // 가까이 가면 안내 문구 표시
            Player p = Main.LocalPlayer;
            if (!DialogueManager.Active && Vector2.Distance(p.Center, NPC.Center) <= DialogueManager.TalkRange)
            {
                float bob = (float)System.Math.Sin(Main.GameUpdateCount * 0.08f) * 3f;
                Vector2 textPos = NPC.Top - screenPos + new Vector2(0f, -DrawHeight + 14f + bob);
                FText.DrawBorderString(spriteBatch, L.T("npc.talk"), textPos, Color.White, 0.9f, 0.5f, 1f);
            }

            return false; // 기본 그리기는 하지 않음
        }
    }
}