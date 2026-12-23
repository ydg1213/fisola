using fisola.Content.Locale;
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;

namespace fisola.Content.Hud
{
    // HUD 다섯 번째 버튼의 '옷 갈아입히기' 화면. 좌표는 HudFrame.png(2048x768) 기준입니다.
    //  왼쪽: 간판 캐릭터 등신대 / 오른쪽: 모자 · 한벌옷 목록
    //  좌클릭 = 입히기, 우클릭 = 벗기기(기본 복장)
    internal sealed class WardrobePage : HudPage
    {
        // ---- HudPage (FeedHudSystem이 부름) ----
        public override int Slot => 4;
        public override string ButtonTip(Player player) => L.T("hud.btn.wardrobe");
        public override void OnHudOpen() => Reset();
        public override void OnEnter() => Reset();
        public override void Update(Player player, HudInput input) => Update(input.Mouse, input.Pressed, input.RightPressed);
        public override void DrawButtonIcon(SpriteBatch sb, Player player, Rectangle button, bool hover) => DrawButtonIcon(sb, button, hover);
        public override void Draw(SpriteBatch sb, Player player, Point mouse, float textScale, ref string tip) => Draw(sb, mouse, textScale, ref tip);

        // ===== 조정하기 쉬운 값들 =====
        const string HudPath = "fisola/Content/Hud/";
        const string FigurePath = "fisola/Content/Dialogue/Portraits/Happy";   // 등신대로 쓰는 그림 (겹침 그림도 같은 이름 규칙)
        static readonly Rectangle FigureBox = new Rectangle(323, 166, 278, 408);
        static readonly Rectangle ListBox = new Rectangle(611, 169, 1161, 403);
        const float CellSize = 128f;      // 목록 칸 하나의 크기(HUD 좌표)
        const float TabHeight = 46f;

        static bool hatTab = true;        // true: 모자 탭, false: 한벌옷 탭
        static int scrollRow;
        static string notice = "";
        static int noticeTimer;

        static float Scale => FeedHudSystem.PanelScale;

        static void Reset()
        {
            scrollRow = 0;
            noticeTimer = 0;
        }

        static WardrobeItem[] Items => hatTab ? WardrobeItems.Hats : WardrobeItems.Outfits;

        // ===== 좌표 =====
        static Rectangle TabRect(int i)
        {
            Rectangle box = FeedHudSystem.Scaled(ListBox);
            int w = (int)(box.Width * 0.14f);
            int h = (int)(TabHeight * Scale);
            return new Rectangle(box.X + i * (w + 8), box.Y, w, h);
        }

        static Rectangle GridArea()
        {
            Rectangle box = FeedHudSystem.Scaled(ListBox);
            int top = (int)((TabHeight + 14f) * Scale);
            return new Rectangle(box.X, box.Y + top, box.Width, box.Height - top);
        }

        static int Cell => Math.Max(24, (int)(CellSize * Scale));
        static int Columns => Math.Max(1, GridArea().Width / Cell);
        static int VisibleRows => Math.Max(1, GridArea().Height / Cell);
        static int TotalRows => (Items.Length + Columns - 1) / Columns;

        static Rectangle CellRect(int index)
        {
            Rectangle g = GridArea();
            int col = index % Columns;
            int row = index / Columns - scrollRow;
            return new Rectangle(g.X + col * Cell, g.Y + row * Cell, Cell - 8, Cell - 8);
        }

        static bool IsVisible(int index)
        {
            int row = index / Columns - scrollRow;
            return row >= 0 && row < VisibleRows;
        }

        // ===== 입력 =====
        static void Update(Point mouse, bool pressed, bool rpressed)
        {
            if (noticeTimer > 0) noticeTimer--;

            WardrobePlayer wp = Main.LocalPlayer.GetModPlayer<WardrobePlayer>();

            // 휠 스크롤 (목록 위에서만)
            if (FeedHudSystem.Scaled(ListBox).Contains(mouse))
            {
                int wheel = PlayerInput.ScrollWheelDeltaForUI;
                if (wheel != 0 && TotalRows > VisibleRows)
                {
                    scrollRow = Math.Clamp(scrollRow + (wheel > 0 ? -1 : 1), 0, TotalRows - VisibleRows);
                    PlayerInput.ScrollWheelDeltaForUI = 0;
                }
            }
            scrollRow = Math.Clamp(scrollRow, 0, Math.Max(0, TotalRows - VisibleRows));

            if (pressed)
            {
                for (int i = 0; i < 2; i++)
                {
                    if (!TabRect(i).Contains(mouse))
                        continue;
                    bool toHat = i == 0;
                    if (toHat != hatTab)
                    {
                        hatTab = toHat;
                        scrollRow = 0;
                        SoundEngine.PlaySound(SoundID.MenuTick);
                    }
                    return;
                }
            }

            if (!pressed && !rpressed)
                return;

            WardrobeItem[] list = Items;
            for (int i = 0; i < list.Length; i++)
            {
                if (!IsVisible(i) || !CellRect(i).Contains(mouse))
                    continue;

                if (pressed)
                {
                    if (wp.Worn(hatTab) != list[i].Id)
                    {
                        wp.Set(hatTab, list[i].Id);
                        SoundEngine.PlaySound(SoundID.Item35.WithVolumeScale(0.6f));
                    }
                }
                else if (rpressed && !string.IsNullOrEmpty(wp.Worn(hatTab)))
                {
                    string offKey = "ward." + wp.Worn(hatTab) + ".off";   // 안경처럼 벗는 말이 다른 것은 전용 문구를 씁니다
                    wp.Set(hatTab, "");
                    notice = L.T(L.Has(offKey) ? offKey : hatTab ? "ward.hatOff" : "ward.outfitOff");
                    noticeTimer = 90;
                    SoundEngine.PlaySound(SoundID.MenuClose);
                }
                return;
            }
        }

        // ===== 그리기 =====
        static void DrawButtonIcon(SpriteBatch sb, Rectangle button, bool hover)
        {
            Asset<Texture2D> a = WardrobeLayers.Get(HudPath + "KnitIcon");
            if (a == null || !a.IsLoaded)
                return;
            Texture2D tex = a.Value;
            float size = button.Height * 0.85f * (hover ? 1.1f : 1f);
            float s = size / Math.Max(tex.Width, tex.Height);
            sb.Draw(tex, button.Center.ToVector2(), null, Color.White, 0f, tex.Size() / 2f, s, SpriteEffects.None, 0f);
        }

        static void Draw(SpriteBatch sb, Point mouse, float textScale, ref string tip)
        {
            WardrobePlayer wp = Main.LocalPlayer.GetModPlayer<WardrobePlayer>();
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            Rectangle src = new Rectangle(0, 0, 1, 1);

            // 왼쪽: 등신대 (기본 그림 + 옷 + 모자)
            Rectangle fb = FeedHudSystem.Scaled(FigureBox);
            Asset<Texture2D> fig = WardrobeLayers.Get(FigurePath);
            if (fig != null && fig.IsLoaded)
            {
                Texture2D t = WardrobeLayers.Base(FigurePath, MutationArt.Pick(FigurePath, fig.Value));   // 변이 중이면 변이 모습
                float s = Math.Min(fb.Height * 0.96f / t.Height, fb.Width * 1.25f / t.Width);
                Vector2 pos = new Vector2(fb.Center.X, fb.Bottom);
                Vector2 org = new Vector2(t.Width / 2f, t.Height);
                sb.Draw(t, pos, null, Color.White, 0f, org, s, SpriteEffects.None, 0f);
                WardrobeLayers.Draw(sb, FigurePath, pos, Color.White, org, s);
            }

            // 탭
            string[] tabNames = { L.T("ward.tab.hat"), L.T("ward.tab.outfit") };
            for (int i = 0; i < 2; i++)
            {
                Rectangle r = TabRect(i);
                bool sel = (i == 0) == hatTab;
                bool hover = r.Contains(mouse);
                sb.Draw(pixel, r, src, sel ? new Color(255, 215, 90) * 0.28f : Color.White * (hover ? 0.16f : 0.08f));
                FText.DrawBorderString(sb, tabNames[i], r.Center.ToVector2(), sel ? Color.Gold : Color.White,
                    textScale * 0.9f, 0.5f, 0.5f);
            }

            // 목록
            WardrobeItem[] list = Items;
            string worn = wp.Worn(hatTab);
            Rectangle grid = GridArea();

            for (int i = 0; i < list.Length; i++)
            {
                if (!IsVisible(i))
                    continue;

                WardrobeItem w = list[i];
                Rectangle r = CellRect(i);
                bool on = worn == w.Id;
                bool hover = r.Contains(mouse);

                sb.Draw(pixel, r, src, on ? new Color(255, 215, 90) * 0.22f : Color.White * (hover ? 0.15f : 0.07f));

                Asset<Texture2D> icon = WardrobeLayers.Get(HudPath + w.Icon);
                if (icon != null && icon.IsLoaded)
                {
                    Texture2D t = icon.Value;
                    float s = r.Height * 0.62f / Math.Max(t.Width, t.Height);
                    sb.Draw(t, new Vector2(r.Center.X, r.Y + r.Height * 0.42f), null, Color.White, 0f, t.Size() / 2f, s,
                        SpriteEffects.None, 0f);
                }

                FText.DrawBorderString(sb, w.Name, new Vector2(r.Center.X, r.Bottom - 6f * Scale),
                    on ? Color.Gold : Color.White, textScale * 0.78f, 0.5f, 1f);

                if (on)
                    FText.DrawBorderString(sb, L.T("ward.wearing"), new Vector2(r.Right - 4f, r.Y + 3f), new Color(150, 255, 170),
                        textScale * 0.62f, 1f, 0f);

                if (hover)
                    tip = w.Name + "\n" + w.Desc + "\n" + L.T("ward.tipAction");
            }

            if (list.Length == 0)
                FText.DrawBorderString(sb, L.T(hatTab ? "ward.noHats" : "ward.noOutfits"), grid.Center.ToVector2(),
                    Color.White * 0.7f, textScale * 0.85f, 0.5f, 0.5f);

            // 안내 / 스크롤
            FText.DrawBorderString(sb, L.T("ward.help"),
                new Vector2(grid.Right - 6f, FeedHudSystem.Scaled(ListBox).Y + 14f * Scale),
                new Color(190, 215, 255), textScale * 0.7f, 1f, 0f);

            if (TotalRows > VisibleRows)
                FText.DrawBorderString(sb, L.F("common.scroll", scrollRow + 1, TotalRows - VisibleRows + 1),
                    new Vector2(grid.Right - 6f, grid.Bottom - 4f), Color.White * 0.8f, textScale * 0.65f, 1f, 1f);

            if (noticeTimer > 0)
            {
                float fade = MathHelper.Clamp(noticeTimer / 20f, 0f, 1f);
                FText.DrawBorderString(sb, notice, new Vector2(fb.Center.X, fb.Y - 6f * Scale),
                    new Color(150, 255, 170) * fade, textScale * 0.85f, 0.5f, 1f);
            }
        }
    }
}
