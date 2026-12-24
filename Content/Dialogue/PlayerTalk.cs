using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using fisola.Content.Locale;

namespace fisola.Content.Dialogue
{
    // 플레이어가 말하는 대화창: 단순한 사각형 + 이름 + 지금 입고 있는 모습 그대로의 내 캐릭터
    internal static class PlayerTalk
    {
        const float HeightRatio = 0.26f;    // 캐릭터 높이 = 화면 높이 x 이 값
        static readonly Color Fill = new Color(18, 20, 32), Border = new Color(225, 228, 240);
        static bool failed;

        public static void DrawBox(SpriteBatch sb, Rectangle r)
        {
            DrawPlayer(sb, new Vector2(r.Center.X, r.Y + 6f));

            Texture2D px = TextureAssets.MagicPixel.Value;
            Rectangle one = new Rectangle(0, 0, 1, 1);
            sb.Draw(px, r, one, Fill * 0.94f);
            const int T = 2;
            sb.Draw(px, new Rectangle(r.X, r.Y, r.Width, T), one, Border);
            sb.Draw(px, new Rectangle(r.X, r.Bottom - T, r.Width, T), one, Border);
            sb.Draw(px, new Rectangle(r.X, r.Y, T, r.Height), one, Border);
            sb.Draw(px, new Rectangle(r.Right - T, r.Y, T, r.Height), one, Border);
            FText.DrawBorderString(sb, Main.LocalPlayer.name, new Vector2(r.X + r.Width * 0.06f, r.Y + r.Height * 0.08f), new Color(180, 200, 235),
                Math.Clamp(r.Width / 1100f, 0.7f, 1.2f));
        }

        // feet: 발이 놓일 자리 (UI 좌표)
        static void DrawPlayer(SpriteBatch sb, Vector2 feet)
        {
            if (failed)
                return;
            Player p = Main.LocalPlayer;
            float scale = Main.screenHeight / Main.UIScale * HeightRatio / 56f;

            // 서 있는 자세로 잠시 바꿔서 그리고 되돌림
            var keep = (p.direction, p.gravDir, p.fullRotation, p.headFrame, p.bodyFrame, p.legFrame, p.itemAnimation, p.selectedItem,
                p.mount._active, p.wingFrame, p.headRotation, p.bodyRotation, p.legRotation, p.immuneAlpha);
            Item held = p.inventory[p.selectedItem];
            bool menu = Main.gameMenu;
            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, Main.Rasterizer, null, Main.UIScaleMatrix);
            try
            {
                p.direction = 1;
                p.gravDir = 1f;
                p.fullRotation = p.headRotation = p.bodyRotation = p.legRotation = 0f;
                p.headFrame.Y = p.bodyFrame.Y = p.legFrame.Y = 0;
                p.itemAnimation = 0;
                p.mount._active = false;
                p.immuneAlpha = 0;
                p.inventory[p.selectedItem] = new Item();
                Main.gameMenu = true;   // 캐릭터 선택 화면처럼 주변 밝기와 상관없이 환하게 그림
                Vector2 at = feet - p.Size * new Vector2(0.5f, 1f) + Main.screenPosition;
                Main.PlayerRenderer.DrawPlayer(Main.Camera, p, at, 0f, Vector2.Zero, 0f, scale);
            }
            catch (Exception e)
            {
                failed = true;   // 다른 모드와 부딪혀도 대화는 계속되게 함
                ModContent.GetInstance<FisolaMod>().Logger.Warn("Player portrait failed: " + e.Message);
            }
            finally
            {
                Main.gameMenu = menu;
                p.inventory[p.selectedItem] = held;
                (p.direction, p.gravDir, p.fullRotation, p.headFrame, p.bodyFrame, p.legFrame, p.itemAnimation, p.selectedItem,
                    p.mount._active, p.wingFrame, p.headRotation, p.bodyRotation, p.legRotation, p.immuneAlpha) = keep;
                sb.End();
                sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, Main.Rasterizer, null, Main.UIScaleMatrix);
            }
        }
    }
}
