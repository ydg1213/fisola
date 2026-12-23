using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using fisola.Content.Locale;

namespace fisola.Content.Hud
{
    // HUD 일곱 번째 버튼의 '언어 변경' 화면. 좌표는 HudFrame.png(2048x768) 기준입니다.
    //  언어 카드를 클릭하면 이 모드에서 보이는 글자가 바로 그 언어로 바뀝니다. (게임 자체 언어는 그대로)
    internal sealed class LanguagePage : HudPage
    {
        // ---- HudPage (FeedHudSystem이 부름) ----
        public override int Slot => 6;
        public override string ButtonTip(Player player) => L.T("hud.btn.language");
        public override void OnEnter() => Reset();
        public override void Update(Player player, HudInput input) => Update(input.Mouse, input.Pressed);
        public override void DrawButtonIcon(SpriteBatch sb, Player player, Rectangle button, bool hover) => DrawButtonIcon(sb, button, hover);
        public override void Draw(SpriteBatch sb, Player player, Point mouse, float textScale, ref string tip) => Draw(sb, mouse, textScale);

        static readonly Rectangle Area = new Rectangle(323, 166, 1449, 408);
        const float HeaderHeight = 62f;
        const int Columns = 3;
        const float Gap = 14f;

        static int flashTimer;
        static int flashIndex = -1;

        static float Scale => FeedHudSystem.PanelScale;

        static void Reset()
        {
            flashTimer = 0;
        }

        public override void Unload()
        {
            flashIndex = -1;
        }

        static Rectangle CardRect(int i)
        {
            Rectangle a = FeedHudSystem.Scaled(Area);
            int top = (int)(HeaderHeight * Scale);
            int gap = (int)(Gap * Scale);
            int rows = (L.Count + Columns - 1) / Columns;
            int w = (a.Width - gap * (Columns - 1)) / Columns;
            int h = (a.Height - top - gap * (rows - 1)) / rows;
            int col = i % Columns, row = i / Columns;
            return new Rectangle(a.X + col * (w + gap), a.Y + top + row * (h + gap), w, h);
        }

        // ===== 입력 =====
        static void Update(Point mouse, bool pressed)
        {
            if (flashTimer > 0) flashTimer--;
            if (!pressed)
                return;

            for (int i = 0; i < L.Count; i++)
            {
                if (!CardRect(i).Contains(mouse))
                    continue;
                var lang = (ModLanguage)i;
                if (lang != L.Current)
                {
                    L.Set(lang);
                    flashIndex = i;
                    flashTimer = 30;
                    SoundEngine.PlaySound(SoundID.MenuTick);
                }
                return;
            }
        }

        // ===== 그리기 =====
        // 버튼 아이콘: "文A" 글자 (모드 글꼴로 그림)
        static void DrawButtonIcon(SpriteBatch sb, Rectangle button, bool hover)
        {
            float ts = button.Height / FText.LineSpacing * 0.9f * (hover ? 1.1f : 1f);
            FText.DrawBorderString(sb, "文A", button.Center.ToVector2(), new Color(255, 230, 140), ts, 0.5f, 0.45f);
        }

        static void Draw(SpriteBatch sb, Point mouse, float textScale)
        {
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            Rectangle src = new Rectangle(0, 0, 1, 1);
            Rectangle a = FeedHudSystem.Scaled(Area);

            // 제목 / 안내
            FText.DrawBorderString(sb, L.T("lang.title"), new Vector2(a.X + 6f * Scale, a.Y + 6f * Scale),
                Color.Gold, textScale * 1.15f);
            FText.DrawBorderString(sb, L.T("lang.help"), new Vector2(a.Right - 6f * Scale, a.Y + 14f * Scale),
                new Color(190, 215, 255), textScale * 0.72f, 1f, 0f);

            for (int i = 0; i < L.Count; i++)
            {
                Rectangle r = CardRect(i);
                bool current = (int)L.Current == i;
                bool hover = r.Contains(mouse);

                Color bg = current ? new Color(255, 215, 90) * 0.22f : Color.White * (hover ? 0.14f : 0.07f);
                if (flashTimer > 0 && flashIndex == i)
                    bg = Color.Lerp(bg, Color.White * 0.45f, flashTimer / 30f);
                sb.Draw(pixel, r, src, bg);
                if (current)
                    DrawFrame(sb, pixel, src, r, new Color(255, 215, 90), Math.Max(1, (int)(2f * Scale)));

                // 그 언어로 적은 이름 (크게) + 지금 언어로 적은 이름 (작게)
                FText.DrawBorderString(sb, L.NativeNames[i], new Vector2(r.Center.X, r.Center.Y - r.Height * 0.08f),
                    current ? Color.Gold : Color.White, textScale * 1.45f * (hover ? 1.05f : 1f), 0.5f, 0.5f);
                FText.DrawBorderString(sb, L.T("lang.name." + i), new Vector2(r.Center.X, r.Center.Y + r.Height * 0.22f),
                    new Color(190, 215, 255), textScale * 0.78f, 0.5f, 0.5f);

                if (current)
                    FText.DrawBorderString(sb, L.T("lang.inUse"), new Vector2(r.Right - 8f * Scale, r.Y + 6f * Scale),
                        new Color(150, 255, 170), textScale * 0.66f, 1f, 0f);
            }
        }

        static void DrawFrame(SpriteBatch sb, Texture2D pixel, Rectangle src, Rectangle r, Color c, int t)
        {
            sb.Draw(pixel, new Rectangle(r.X, r.Y, r.Width, t), src, c);
            sb.Draw(pixel, new Rectangle(r.X, r.Bottom - t, r.Width, t), src, c);
            sb.Draw(pixel, new Rectangle(r.X, r.Y, t, r.Height), src, c);
            sb.Draw(pixel, new Rectangle(r.Right - t, r.Y, t, r.Height), src, c);
        }
    }
}
