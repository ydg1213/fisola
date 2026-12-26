using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Map;
using Terraria.ModLoader;
using Terraria.UI;
using fisola.Content.Locale;

namespace fisola.Content.Hallucination
{
    // ================================================================
    //  할루시네이션 바이옴을 지도에 항상 표시
    //   - 바이옴이 생기거나 월드에 들어오면, 가 보지 않았어도 눈 전체를 지도에 밝혀 둡니다.
    //   - 멀티에서는 멀리 있는 블럭을 아직 받지 못했으므로, 그 부분은 눈 모양을 계산해서 그립니다.
    //   - 결말에서 바이옴이 지워지면 지도에서도 지웁니다.
    //  각자의 컴퓨터에서만 하는 일입니다 (서버는 지도가 없음).
    // ================================================================
    public class HalluMapReveal : ModSystem
    {
        const int WaitTicks = 30;      // 월드에 들어온 뒤 지도를 다 읽을 때까지 기다림 (60 = 1초)

        static Point? shown;           // 지도에 밝혀 둔 눈의 위치
        static int wait;

        public override void OnWorldLoad() { shown = null; wait = WaitTicks; }
        public override void OnWorldUnload() => shown = null;

        public override void PostUpdateEverything()
        {
            if (Main.dedServ || Main.gameMenu || (wait > 0 && wait-- > 0))
                return;
            Point? now = HalluWorld.Generated ? new Point(HalluWorld.EyeX, HalluWorld.EyeY) : null;
            if (now == shown)
                return;
            if (shown != null)
                Refresh(shown.Value, false);
            if (now != null)
                Refresh(now.Value, true);
            shown = now;
            Main.refreshMap = true;
        }

        // reveal = true: 눈을 밝힘 / false: 지워진 자리를 지금 모습(하늘)으로 고침
        static void Refresh(Point eye, bool reveal)
        {
            foreach (HalluWorld.Cell c in HalluWorld.Cells())
            {
                int x = eye.X + c.X, y = eye.Y + c.Y;
                if (!WorldGen.InWorld(x, y, 10) || (reveal && c.Tile < 0 && c.Wall == 0))   // 눈꼬리 끝의 빈칸은 밝히지 않음
                    continue;
                if (Main.netMode != NetmodeID.MultiplayerClient || Main.sectionManager.TileLoaded(x, y))
                {
                    Main.Map.Update(x, y, 255);
                }
                else if (reveal && Main.Map[x, y].Light == 0)
                {
                    int look = c.Tile >= 0 ? MapHelper.TileToLookup(c.Tile, 0) : MapHelper.wallLookup[c.Wall];
                    MapTile tile = MapTile.Create((ushort)look, 255, 0);
                    Main.Map.SetTile(x, y, ref tile);
                }
            }
        }
    }

    // 지도 위의 눈 아이콘. 큰 지도에서 눈에 마우스를 올리면 이름이 나옵니다.
    public class HalluMapLayer : ModMapLayer
    {
        const float IconUntil = 1.2f;  // 이보다 크게 확대하면 눈이 그대로 보이므로 아이콘을 숨김

        static Asset<Texture2D> icon;

        public override void Load()
        {
            if (!Main.dedServ)
                icon = ModContent.Request<Texture2D>("fisola/Content/Hallucination/HalluMapIcon");
        }

        public override void Unload() => icon = null;

        public override void Draw(ref MapOverlayDrawContext context, ref string text)
        {
            if (!HalluWorld.Generated || icon == null || !icon.IsLoaded)
                return;

            Vector2 center = new Vector2(HalluWorld.EyeX + HalluWorld.EyeW / 2f, HalluWorld.EyeY + HalluWorld.EyeH / 2f);
            bool hover = false;
            if (context.MapScale < IconUntil || !Main.mapFullscreen)
                hover = context.Draw(icon.Value, center, Color.White, new SpriteFrame(1, 1), 1f, 1.25f, Alignment.Center).IsMouseOver;
            if (!Main.mapFullscreen)
                return;

            Vector2 screen = (center - context.MapPosition) * context.MapScale + context.MapOffset;
            Vector2 away = (Main.MouseScreen - screen) / context.MapScale;
            hover |= Math.Abs(away.X) < HalluWorld.EyeW / 2f && Math.Abs(away.Y) <= HalluWorld.HalfHeight((int)away.X + HalluWorld.EyeW / 2);
            if (!hover)
                return;

            string name = L.T("hud.btn.hallu");
            if (FText.NeedsAtlas(name))
                FText.DrawBorderString(Main.spriteBatch, name, Main.MouseScreen + new Vector2(18f, 18f), Color.White);
            else
                text = name;
        }
    }
}
