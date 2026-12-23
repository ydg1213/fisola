using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using fisola.Content.Hallucination.Boss;
using fisola.Content.Locale;

namespace fisola.Content.Hallucination
{
    // ================================================================
    //  시대의 벽을 쓰러뜨린 뒤의 결말
    //   - WallDowned: 보스를 잡았는지 (월드 저장). 할루의 선택지 대화 조건
    //   - Erased: 결말에서 '슬롭' 또는 '숭배'를 골라 할루와 바이옴이 사라진 월드 (월드 저장)
    //     사라진 월드에서는 바이옴과 할루가 다시 생기지 않습니다. (복구 퀘스트를 마치면 다시 생김)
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
        enum Packet : byte { EraseWorld, ChoiceMade, Restore }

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
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.WorldData);
        }

        // 복구 퀘스트 완료: 바이옴과 할루를 되살림 (실제 생성은 HalluWorld가 다음 검사 때 함)
        public static void RequestRestore(Player player)
        {
            if (Main.netMode == NetmodeID.SinglePlayer)
                Restore();
            else if (Main.netMode == NetmodeID.MultiplayerClient)
                Send(Packet.Restore);
        }

        static void Send(Packet type)
        {
            ModPacket p = ModContent.GetInstance<FisolaMod>().GetPacket();
            p.Write((byte)type);
            p.Send();
        }

        static void Restore()
        {
            if (!Erased)
                return;
            Erased = false;
            ChoiceMade = true;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.WorldData);
        }

        // 결말 선택에서 부름 (선택한 플레이어의 컴퓨터에서 실행)
        //  싱글: 바이옴과 할루를 월드에서 지움
        //  멀티: 월드는 그대로 둠. 고른 사람에게만 할루가 보이지 않음 (RestoreQuest.HaluGoneFor)
        public static void RequestErase(Player player)
        {
            if (Main.netMode == NetmodeID.SinglePlayer)
                EraseWorld();
        }

        // FisolaNet.Handle에서 첫 바이트(종류)를 읽은 뒤 부름
        public static void HandlePacket(byte packetType, BinaryReader reader, int whoAmI)
        {
            Packet type = (Packet)packetType;
            if (type == Packet.ChoiceMade)
                reader.ReadByte();   // 예전 버전과 맞추기 위한 자리 (지금은 보내지 않음)
            if (Main.netMode != NetmodeID.Server)
                return;
            if (type == Packet.EraseWorld)
                EraseWorld();

            else if (type == Packet.Restore)
                Restore();
        }

        // 할루시네이션 바이옴의 블럭·벽인지 (이 폴더의 코드로 만든 것만)
        static bool IsHallu(object o) => o != null && o.GetType().Namespace == typeof(HalluEnding).Namespace;

        // 월드에서 할루시네이션 바이옴(블럭·벽)과 할루만 지움 (서버 / 싱글)
        //  캐릭터의 아이템, 피솔라 등 이 모드의 다른 것들은 그대로 둡니다.
        public static void EraseWorld()
        {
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
                    if (Main.netMode == NetmodeID.Server)
                        NetMessage.SendTileSquare(-1, x0, y0, Chunk, Chunk);
                }

            int halu = ModContent.NPCType<Halu>();
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC n = Main.npc[i];
                if (n.active && n.type == halu)
                {
                    n.active = false;
                    if (Main.netMode == NetmodeID.Server)
                        NetMessage.SendData(MessageID.SyncNPC, number: i);
                }
            }
            HalluWorld.Forget();
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.WorldData);
        }
    }
}
