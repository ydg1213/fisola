using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace fisola.Content.NPCs
{
    public class SleeperSystem : ModSystem
    {
        const int SpawnOffsetTiles = 8; // 월드 스폰 지점에서 오른쪽으로 떨어진 거리 (칸)

        static bool placed;      // 이 월드에서 이미 자리를 정했는지
        static int homeX, homeY; // 그녀가 있는 타일 좌표 (땅 표면)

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

            // NPC가 없으면 항상 다시 소환 (떠나는 기능 없음)
            int type = ModContent.NPCType<SleepingGirl>();
            if (!NPC.AnyNPCs(type))
            {
                int idx = NPC.NewNPC(new EntitySource_WorldGen(), homeX * 16 + 8, homeY * 16, type);
                if (idx >= 0 && idx < Main.maxNPCs)
                    Main.npc[idx].netUpdate = true;
            }
        }
    }
}