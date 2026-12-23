using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using fisola.Content.Hallucination.Boss;
using fisola.Content.Hallucination.Restore;
using fisola.Content.Locale;

namespace fisola.Content.Hallucination
{
    // ================================================================
    //  시대의 벽을 쓰러뜨린 뒤의 결말
    //   - WallDowned: 보스를 잡았는지 (월드 저장). 할루의 선택지 대화 조건
    //   - Erased: 결말에서 '슬롭' 또는 '숭배'를 골라 할루와 바이옴이 사라진 월드 (월드 저장)
    //     싱글에서만 쓰는 표시: 사라진 월드에서는 바이옴과 할루가 다시 생기지 않습니다. (복구 퀘스트를 마치면 다시 생김)
    //     멀티에서는 바이옴이 모두의 것이라 이 표시를 무시하고 항상 있습니다. (HalluWorld)
    //   - ChoiceMade: 결말에서 선택지를 하나라도 고른 월드 (월드 저장). 이때부터 복구 퀘스트 아이템이 떨어짐
    //   - LastChoice: 마지막으로 고른 선택지 번호 (-1 = 모름). 숭배(3)면 [인간의 영혼], 그 밖은 [기계의 소망]
    // ================================================================
    public class HalluEnding : ModSystem
    {
        public static bool WallDowned { get; private set; }
        public static bool Erased { get; private set; }
        public static bool ChoiceMade { get; private set; }
        public static int LastChoice { get; private set; } = -1;

        public override void OnWorldLoad() { WallDowned = Erased = ChoiceMade = false; LastChoice = -1; }
        public override void OnWorldUnload() { WallDowned = Erased = ChoiceMade = false; LastChoice = -1; }

        public override void SaveWorldData(TagCompound tag)
        {
            tag["wallDowned"] = WallDowned;
            tag["fisolaErased"] = Erased;
            tag["halluChoiceMade"] = ChoiceMade;
            tag["halluLastChoice"] = LastChoice;
        }

        public override void LoadWorldData(TagCompound tag)
        {
            WallDowned = tag.GetBool("wallDowned");
            Erased = tag.GetBool("fisolaErased");
            ChoiceMade = tag.GetBool("halluChoiceMade") || Erased;   // 업데이트 전에 지워진 월드도 인정
            LastChoice = tag.ContainsKey("halluLastChoice") ? tag.GetInt("halluLastChoice") : -1;
        }

        public override void NetSend(BinaryWriter writer)
        {
            writer.Write(WallDowned);
            writer.Write(Erased);
            writer.Write(ChoiceMade);
            writer.Write((sbyte)LastChoice);
        }

        public override void NetReceive(BinaryReader reader)
        {
            WallDowned = reader.ReadBoolean();
            Erased = reader.ReadBoolean();
            ChoiceMade = reader.ReadBoolean();
            LastChoice = reader.ReadSByte();
        }

        // 보스가 죽을 때 (서버 / 싱글)
        public static void MarkWallDowned()
        {
            WallDowned = true;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.WorldData);
        }

        // ===== 지우기 =====
        // 결말에서 선택지를 골랐다는 월드 표시 (싱글 전용 기록. 멀티에서는 선택이 플레이어마다 따로 저장됨)
        public static void RequestChoiceMark(Player player, int choice)
        {
            if (Main.netMode == NetmodeID.SinglePlayer)
                MarkChoice(choice);
        }

        static void MarkChoice(int choice)
        {
            ChoiceMade = true;
            LastChoice = choice;
        }

        // 복구 퀘스트 완료: 바이옴과 할루를 되살림 (실제 생성은 HalluWorld가 다음 검사 때 함)
        //  멀티: 바이옴은 원래 그대로 있고, 완료한 사람에게만 할루가 다시 보임 (RestoreQuest.HaluGoneFor)
        public static void RequestRestore(Player player)
        {
            if (Main.netMode == NetmodeID.SinglePlayer)
                Restore();
        }

        // 멀티에서 복구 퀘스트를 마친 뒤 자기 싱글 월드로 돌아온 경우: 지워진 표시를 풀어 줌 (싱글에서 1초마다)
        public static void RestoreIfDone(Player player)
        {
            if (Erased && RestoreQuest.All.Any(q => q.IsDone(player)) && !RestoreQuest.Pending(player))
                Restore();
        }

        static void Restore()
        {
            if (!Erased)
                return;
            Erased = false;
            ChoiceMade = true;
        }

        // 결말 선택에서 부름 (선택한 플레이어의 컴퓨터에서 실행)
        //  싱글: 바이옴과 할루를 월드에서 지움
        //  멀티: 월드는 그대로 둠. 고른 사람에게만 할루가 보이지 않음 (RestoreQuest.HaluGoneFor)
        public static void RequestErase(Player player)
        {
            if (Main.netMode == NetmodeID.SinglePlayer)
                EraseWorld();
        }

        // 할루시네이션 바이옴의 블럭·벽인지 (이 폴더의 코드로 만든 것만)
        static bool IsHallu(object o) => o != null && o.GetType().Namespace == typeof(HalluEnding).Namespace;

        // 월드에서 할루시네이션 바이옴(블럭·벽)과 할루만 지움 (싱글 전용)
        //  캐릭터의 아이템, 피솔라 등 이 모드의 다른 것들은 그대로 둡니다.
        public static void EraseWorld()
        {
            if (Main.netMode != NetmodeID.SinglePlayer)
                return;   // 멀티에서는 바이옴이 모두의 것
            Erased = true;
            ChoiceMade = true;

            const int Chunk = 40;
            int cw = Main.maxTilesX / Chunk + 1, ch = Main.maxTilesY / Chunk + 1;
            var dirty = new bool[cw, ch];
            for (int x = 0; x < Main.maxTilesX; x++)
                for (int y = 0; y < Main.maxTilesY; y++)
                {
                    Tile t = Main.tile[x, y];
                    bool changed = false;
                    if (t.HasTile && IsHallu(TileLoader.GetTile(t.TileType)))
                    {
                        t.ClearTile();
                        changed = true;
                    }
                    if (t.WallType > 0 && IsHallu(WallLoader.GetWall(t.WallType)))
                    {
                        t.WallType = 0;
                        changed = true;
                    }
                    if (changed)
                        dirty[x / Chunk, y / Chunk] = true;
                }
            for (int cx = 0; cx < cw; cx++)
                for (int cy = 0; cy < ch; cy++)
                {
                    if (!dirty[cx, cy]) continue;
                    int x0 = cx * Chunk, y0 = cy * Chunk;
                    WorldGen.RangeFrame(x0, y0, x0 + Chunk, y0 + Chunk);
                }

            int halu = ModContent.NPCType<Halu>();
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC n = Main.npc[i];
                if (n.active && n.type == halu)
                    n.active = false;
            }
            HalluWorld.Forget();
        }
    }
}
