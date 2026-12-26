using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Chat;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.UI;
using fisola.Content.Locale;
using fisola.Content.Net;

namespace fisola.Content.Hallucination
{
    // ================================================================
    //  할루시네이션 바이옴: 하늘에 떠 있는 거대한 눈 (가로 500 x 세로 100 칸)
    //   - 기계 보스 3종을 모두 잡으면 하늘의 빈 공간에 한 번만 생깁니다. (위치는 월드에 저장)
    //   - 월드에 하나뿐이고 멀티에서는 모두가 함께 씁니다. 누가 어떤 결말을 골라도 멀티에서는 사라지지 않습니다.
    //   - 양쪽 눈꼬리의 통로(눈물샘)로 들어가면 가운데 동공 방에 할루가 있습니다.
    //   - 바이옴 블럭은 골렘을 잡은 뒤부터 부술 수 있습니다.
    //   - 지도에는 가 보지 않아도 항상 보입니다. (HalluMap.cs)
    // ================================================================
    public class HalluWorld : ModSystem
    {
        // ===== 조정하기 쉬운 숫자들 =====
        public const int EyeW = 500, EyeH = 100;      // 눈 크기 (칸)
        const int Margin = 10;                        // 찾는 빈 공간의 여유 (사방 10칸)
        const float LidHeight = 48f;                  // 눈 가운데의 반높이
        const float LidCurve = 1.7f;                  // 눈꼬리 뾰족함 (클수록 둥근 아몬드)
        const int IrisRadius = 45;                    // 홍채 반지름 (지름 90)
        const int PupilRadius = 20;                   // 동공 반지름 (지름 40)
        const int PupilRim = 3;                       // 동공 테두리 두께 (안쪽은 빈 방)
        const int TunnelTop = -2, TunnelBottom = 1;   // 통로 높이 (가운데 기준, 4칸)
        const int LipLength = 8;                      // 눈꼬리 밖으로 튀어나온 통로 길이
        const int BiomeTileCount = 250;               // 화면 근처에 이만큼 있으면 바이옴 안

        public static bool Generated { get; private set; }
        public static int EyeX, EyeY;                 // 눈 왼쪽 위 칸 좌표

        public static bool Breakable => NPC.downedGolemBoss;

        // 결말에서 월드가 지워졌을 때 (HalluEnding.EraseWorld)
        internal static void Forget() { Generated = false; }

        // 할루가 서 있는 곳 (동공 방 바닥 위, 픽셀 좌표 = 발밑 가운데)
        public static Vector2 HaluHome => new Vector2((EyeX + EyeW / 2) * 16 + 8, (EyeY + EyeH / 2 + TunnelBottom + 1) * 16);

        // ===== 저장 =====
        public override void OnWorldLoad() { Generated = false; EyeX = EyeY = 0; }
        public override void OnWorldUnload() { Generated = false; }

        public override void SaveWorldData(TagCompound tag)
        {
            tag["halluGenerated"] = Generated;
            tag["halluX"] = EyeX;
            tag["halluY"] = EyeY;
        }

        public override void LoadWorldData(TagCompound tag)
        {
            Generated = tag.GetBool("halluGenerated");
            EyeX = tag.GetInt("halluX");
            EyeY = tag.GetInt("halluY");
        }

        public override void NetSend(BinaryWriter writer)
        {
            writer.Write(Generated);
            writer.Write(EyeX);
            writer.Write(EyeY);
        }

        public override void NetReceive(BinaryReader reader)
        {
            Generated = reader.ReadBoolean();
            EyeX = reader.ReadInt32();
            EyeY = reader.ReadInt32();
        }

        // ===== 생성 조건 검사 / 할루 소환 =====
        public override void PostUpdateWorld()
        {
            if (Main.netMode == NetmodeID.MultiplayerClient || Main.GameUpdateCount % 60 != 0)
                return;

            bool anyPlayer = false;
            for (int i = 0; i < Main.maxPlayers; i++)
                if (Main.player[i].active) { anyPlayer = true; break; }
            if (!anyPlayer)
                return;

            // 결말에서 지운 월드 (싱글). 멀티로 열면 바이옴이 다시 생겨 모두가 쓰고, 싱글로 돌아오면 다시 사라짐
            if (Main.netMode == NetmodeID.SinglePlayer)
            {
                HalluEnding.RestoreIfDone(Main.LocalPlayer);
                if (HalluEnding.Erased)
                {
                    if (Generated)
                        HalluEnding.EraseWorld();
                    return;
                }
            }

            if (!Generated && NPC.downedMechBoss1 && NPC.downedMechBoss2 && NPC.downedMechBoss3)
                Generate();

            if (Generated)
            {
                int type = ModContent.NPCType<Halu>();
                if (!NPC.AnyNPCs(type))
                {
                    Vector2 home = HaluHome;
                    int idx = NPC.NewNPC(new EntitySource_WorldGen(), (int)home.X, (int)home.Y, type);
                    if (idx >= 0 && idx < Main.maxNPCs)
                        Main.npc[idx].netUpdate = true;
                }
            }
        }

        static void Generate()
        {
            bool clear = !FindSpot(out int sx, out int sy);
            EyeX = sx + Margin;
            EyeY = sy + Margin;

            if (clear)   // 완전히 빈 곳이 없으면 가장 빈 곳을 비우고 만듦
            {
                for (int x = sx; x < sx + EyeW + Margin * 2; x++)
                    for (int y = sy; y < sy + EyeH + Margin * 2; y++)
                        if (WorldGen.InWorld(x, y, 2))
                            Main.tile[x, y].ClearEverything();
            }

            Build(EyeX, EyeY);
            Generated = true;

            if (Main.netMode == NetmodeID.Server)
            {
                for (int x = EyeX - LipLength - 2; x < EyeX + EyeW + LipLength + 2; x += 40)
                    for (int y = EyeY - 12; y < EyeY + EyeH + 2; y += 40)
                        NetMessage.SendTileSquare(-1, x, y, 40, 40);
                NetMessage.SendData(MessageID.WorldData);
                FisolaNet.Packet(FisolaNet.HalluSpawned).Send();   // 각자 고른 언어로 표시
            }
            else
            {
                AnnounceSpawn();
            }
        }

        // "하늘에서 거대한 시선이 느껴집니다..." (받는 사람의 언어로)
        internal static void AnnounceSpawn() => FText.Chat(L.T("hallu.spawn"), new Color(120, 230, 255));

        // 하늘에서 (눈 + 여유) 크기의 완전히 빈 자리를 찾음. 월드 가운데에 가까운 곳 우선.
        static bool FindSpot(out int bestX, out int bestY)
        {
            int w = EyeW + Margin * 2, h = EyeH + Margin * 2;
            int edge = 60;
            int yMin = 45;
            int yMax = Math.Max(yMin, (int)(Main.worldSurface * 0.6) - h);
            int preferred = Math.Clamp((int)(Main.worldSurface * 0.22), yMin, yMax);
            int center = Main.maxTilesX / 2;

            var ys = new List<int>();
            for (int y = yMin; y <= yMax; y += 6)
                ys.Add(y);
            ys.Sort((a, b) => Math.Abs(a - preferred).CompareTo(Math.Abs(b - preferred)));

            bestX = Math.Clamp(center - w / 2, edge, Main.maxTilesX - edge - w);
            bestY = preferred;
            int fewest = int.MaxValue;
            bool[] blocked = new bool[Main.maxTilesX];

            foreach (int top in ys)
            {
                for (int x = edge; x < Main.maxTilesX - edge; x++)
                {
                    blocked[x] = false;
                    for (int y = top; y < top + h; y++)
                    {
                        Tile t = Main.tile[x, y];
                        if (t.HasTile || t.LiquidAmount > 0)
                        {
                            blocked[x] = true;
                            break;
                        }
                    }
                }

                // 폭 w의 창을 밀어 가며 막힌 열의 수를 셈
                int count = 0;
                for (int x = edge; x < edge + w; x++)
                    if (blocked[x]) count++;

                int foundX = -1, foundDist = int.MaxValue;
                for (int x = edge; x + w <= Main.maxTilesX - edge; x++)
                {
                    if (x > edge)
                    {
                        if (blocked[x - 1]) count--;
                        if (blocked[x + w - 1]) count++;
                    }
                    int dist = Math.Abs(x + w / 2 - center);
                    if (count == 0 && dist < foundDist)
                    {
                        foundDist = dist;
                        foundX = x;
                    }
                    if (count < fewest)
                    {
                        fewest = count;
                        bestX = x;
                        bestY = top;
                    }
                }

                if (foundX >= 0)
                {
                    bestX = foundX;
                    bestY = top;
                    return true;
                }
            }
            return false;
        }

        // ===== 눈 모양 만들기 =====
        internal static float HalfHeight(int lx)
        {
            float u = Math.Abs((lx - EyeW / 2f) / (EyeW / 2f));
            if (u >= 1f) return 0f;
            return LidHeight * (1f - (float)Math.Pow(u, LidCurve));
        }

        // 눈을 이루는 칸 하나 (눈 왼쪽 위 기준 좌표). Tile = -1이면 빈 칸, Wall = 0이면 벽 없음
        public readonly record struct Cell(int X, int Y, int Tile, int Wall);

        // 눈 전체의 모양. 월드에 짓는 일(Build)과 지도에 표시하는 일(HalluMap)이 함께 씀
        public static IEnumerable<Cell> Cells()
        {
            int shell = ModContent.TileType<HalluShellTile>();
            int sclera = ModContent.TileType<ScleraCrystalTile>();
            int iris = ModContent.TileType<IrisCircuitTile>();
            int pupil = ModContent.TileType<PupilVoidTile>();
            int brick = ModContent.TileType<DataBrickTile>();
            int platform = ModContent.TileType<TearPlatformTile>();
            int scleraWall = ModContent.WallType<ScleraWallTile>();
            int circuitWall = ModContent.WallType<CircuitWallTile>();

            int cx = EyeW / 2, cy = EyeH / 2;

            for (int lx = -LipLength; lx < EyeW + LipLength; lx++)
            {
                float hh = HalfHeight(lx);
                float u = Math.Abs((lx - cx) / (float)cx);
                float shellT = 3f + 3f * (1f - Math.Min(1f, u));

                for (int ly = 0; ly < EyeH; ly++)
                {
                    int dx = lx - cx, dy = ly - cy;
                    float r = (float)Math.Sqrt(dx * dx + dy * dy);
                    bool inEye = lx >= 0 && lx < EyeW && Math.Abs(dy) <= hh;
                    bool tunnelRow = dy >= TunnelTop && dy <= TunnelBottom;
                    bool tunnelEdge = dy == TunnelTop - 1 || dy == TunnelBottom + 1;
                    bool inRoom = r <= PupilRadius - PupilRim;

                    int tile = -1, wall = 0;
                    if (inEye)
                    {
                        if (Math.Abs(dy) > hh - shellT) tile = shell;
                        else if (r <= PupilRadius) tile = inRoom ? -1 : pupil;
                        else if (r <= IrisRadius) tile = iris;
                        else tile = sclera;

                        wall = r <= IrisRadius ? circuitWall : scleraWall;
                    }

                    // 눈꼬리에서 동공 방까지 이어지는 통로 (위아래는 데이터 벽돌)
                    if (!inRoom && (inEye || lx < 0 || lx >= EyeW))
                    {
                        if (tunnelRow)
                            tile = -1;
                        else if (tunnelEdge)
                            tile = brick;
                    }

                    // 동공 방 바닥 = 통로 바닥 높이의 눈물 발판
                    if (inRoom && dy == TunnelBottom + 1)
                        tile = platform;

                    // 눈 밖(눈꼬리 끝과 통로 입구)에는 벽 없이 통로 벽돌만
                    if (!inEye && !tunnelEdge)
                        continue;

                    yield return new Cell(lx, ly, tile, wall);
                }
            }

            // 속눈썹 (위 눈꺼풀 바깥쪽으로 비스듬히 솟은 데이터 벽돌)
            for (int lash = 70; lash <= 430; lash += 45)
            {
                float u = (lash - cx) / (float)cx;
                int len = 5 + (int)(5 * (1f - Math.Abs(u)));
                int topY = cy - (int)HalfHeight(lash);
                int dir = Math.Sign(lash - cx);
                for (int s = 1; s <= len; s++)
                    yield return new Cell(lash + dir * (s / 3), topY - s, brick, 0);
            }
        }

        static void Build(int ex, int ey)
        {
            foreach (Cell c in Cells())
            {
                int x = ex + c.X, y = ey + c.Y;
                if (!WorldGen.InWorld(x, y, 10))
                    continue;
                Tile t = Main.tile[x, y];
                t.ClearEverything();
                if (c.Tile >= 0)
                {
                    t.HasTile = true;
                    t.TileType = (ushort)c.Tile;
                }
                t.WallType = (ushort)c.Wall;
            }

            WorldGen.RangeFrame(ex - LipLength - 2, ey - 14, ex + EyeW + LipLength + 2, ey + EyeH + 2);
        }

        // ===== 바이옴 판정 (화면 근처 블럭 수) =====
        public static int NearbyTiles;
        public static bool LocalInBiome => NearbyTiles >= BiomeTileCount;

        public override void TileCountsAvailable(ReadOnlySpan<int> tileCounts)
        {
            NearbyTiles = tileCounts[ModContent.TileType<HalluShellTile>()]
                + tileCounts[ModContent.TileType<ScleraCrystalTile>()]
                + tileCounts[ModContent.TileType<IrisCircuitTile>()]
                + tileCounts[ModContent.TileType<PupilVoidTile>()]
                + tileCounts[ModContent.TileType<DataBrickTile>()];
        }

        // ===== 바이옴 안 화면 효과: 아주 옅은 청록색 + 가끔 글리치 줄무늬 =====
        static float tint;
        static readonly List<Vector3> glitches = new List<Vector3>();   // (y, 높이, 남은 프레임)

        public override void UpdateUI(GameTime gameTime)
        {
            if (Main.gameMenu)
                return;
            float target = LocalInBiome ? 1f : 0f;
            tint = MathHelper.Lerp(tint, target, 0.03f);

            for (int i = glitches.Count - 1; i >= 0; i--)
            {
                Vector3 g = glitches[i];
                g.Z -= 1f;
                if (g.Z <= 0) glitches.RemoveAt(i);
                else glitches[i] = g;
            }
            if (tint > 0.3f && Main.rand.NextBool(80))
                glitches.Add(new Vector3(Main.rand.Next(Main.screenHeight), Main.rand.Next(2, 6), Main.rand.Next(3, 8)));
        }

        public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
        {
            if (tint < 0.01f)
                return;
            layers.Insert(0, new LegacyGameInterfaceLayer("fisola: Hallucination Tint", () =>
            {
                Texture2D px = TextureAssets.MagicPixel.Value;
                Rectangle one = new Rectangle(0, 0, 1, 1);
                Main.spriteBatch.Draw(px, new Rectangle(0, 0, Main.screenWidth, Main.screenHeight), one, new Color(40, 200, 220) * (0.06f * tint));
                foreach (Vector3 g in glitches)
                {
                    int y = (int)g.X, hgt = (int)g.Y;
                    int shift = Main.rand.Next(-12, 13);
                    Main.spriteBatch.Draw(px, new Rectangle(shift, y, Main.screenWidth, hgt), one, new Color(90, 240, 255) * (0.10f * tint));
                    Main.spriteBatch.Draw(px, new Rectangle(-shift, y + hgt, Main.screenWidth, Math.Max(1, hgt / 2)), one, new Color(255, 80, 200) * (0.07f * tint));
                }
                return true;
            }, InterfaceScaleType.None));
        }
    }
}
