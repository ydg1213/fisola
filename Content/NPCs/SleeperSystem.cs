using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace fisola.Content.NPCs
{
    // 피솔라가 월드에 언제나 한 명 있게 함 (서버 / 싱글, 1초마다).
    // 어디에 있는지와 어느 집에 사는지는 다른 주민처럼 게임이 월드에 저장함
    public class SleeperSystem : ModSystem
    {
        const int SpawnOffsetTiles = 8; // 월드 스폰 지점에서 오른쪽으로 떨어진 거리 (칸)
        const float LostTiles = 40f;    // 집이 없을 때 처음 자리에서 이만큼 멀어지면 길을 잃은 것으로 봄 (칸)
        const float SeenRange = 1600f;  // 플레이어가 이 안에 있으면 보고 있는 것으로 봄 (픽셀)

        static bool placed;      // 이 월드에서 이미 자리를 정했는지
        static int homeX, homeY; // 처음 나타나는 타일 좌표 (땅 표면)

        // 처음 나타나는 바닥 칸 (아직 자리를 정하지 않았으면 null). 이사해도 바뀌지 않음. 서버 / 싱글에서만
        public static Point? Home => placed ? new Point(homeX, homeY) : null;

        public override void OnWorldLoad() { placed = false; }
        public override void OnWorldUnload() { placed = false; }

        public override void SaveWorldData(TagCompound tag)
        {
            tag["sleeperPlaced"] = placed;
            tag["sleeperX"] = homeX;
            tag["sleeperY"] = homeY;
        }

        public override void LoadWorldData(TagCompound tag)
        {
            placed = tag.GetBool("sleeperPlaced");
            homeX = tag.GetInt("sleeperX");
            homeY = tag.GetInt("sleeperY");
        }

        public override void PostUpdateWorld()
        {
            if (Main.netMode == NetmodeID.MultiplayerClient || Main.GameUpdateCount % 60 != 0)
                return;

            bool anyPlayer = false;
            for (int i = 0; i < Main.maxPlayers; i++)
            {
                if (Main.player[i].active) { anyPlayer = true; break; }
            }
            if (!anyPlayer)
                return;

            if (!placed)
            {
                int x = Main.spawnTileX + SpawnOffsetTiles;
                int y = Main.spawnTileY;

                while (y > 10 && WorldGen.SolidTile(x, y)) y--;
                while (y < Main.maxTilesY - 10 && !WorldGen.SolidTile(x, y)) y++;

                homeX = x;
                homeY = y;
                placed = true;
            }

            int type = ModContent.NPCType<SleepingGirl>();
            if (KeepOne(type))
                return;

            // 없으면 언제나 다시 나타남 (떠나는 기능 없음). 집을 얻기 전에는 처음 자리 근처를 돌아다님
            int idx = NPC.NewNPC(new EntitySource_WorldGen(), homeX * 16 + 8, homeY * 16, type);
            if (idx < 0 || idx >= Main.maxNPCs)
                return;
            NPC npc = Main.npc[idx];
            npc.homeless = true;
            npc.homeTileX = homeX;
            npc.homeTileY = homeY;
            npc.netUpdate = true;
        }

        // 여러 명이 되었으면 한 명만 남김 (집이 있는 쪽을 먼저). 한 명이라도 있으면 true
        static bool KeepOne(int type)
        {
            NPC keep = null;
            foreach (NPC npc in Main.ActiveNPCs)
                if (npc.type == type && (keep == null || (keep.homeless && !npc.homeless)))
                    keep = npc;
            if (keep == null)
                return false;
            BringBack(keep);

            foreach (NPC npc in Main.ActiveNPCs)
            {
                if (npc.type != type || npc.whoAmI == keep.whoAmI)
                    continue;
                npc.active = false;
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.SyncNPC, number: npc.whoAmI);
            }
            return true;
        }

        // 집 없이 멀리 떨어지거나 구덩이에 빠졌으면, 아무도 보지 않을 때 처음 자리로 데려옴
        static void BringBack(NPC npc)
        {
            Vector2 spot = new Vector2(homeX * 16 + 8, homeY * 16);
            if (!npc.homeless || Vector2.Distance(npc.Bottom, spot) < LostTiles * 16f)
                return;
            foreach (Player p in Main.ActivePlayers)
                if (Vector2.Distance(p.Center, npc.Center) < SeenRange || Vector2.Distance(p.Center, spot) < SeenRange)
                    return;
            npc.Bottom = spot;
            npc.velocity = Vector2.Zero;
            npc.homeTileX = homeX;
            npc.homeTileY = homeY;
            npc.netUpdate = true;
        }
    }
}
