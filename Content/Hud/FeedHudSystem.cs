using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using fisola.Content.Locale;

namespace fisola.Content.Hud
{
    // HUD 틀(키 지정, 배경·틀 그리기, 왼쪽 버튼, 화면 전환)을 담당합니다.
    // 각 화면의 내용은 HudPage를 상속한 클래스(FeedPage, SocketPage ...)가 그립니다.
    // 좌표는 모두 HudFrame.png(2048x768) 기준이며, 화면 크기에 맞춰 자동으로 확대/축소됩니다.
    public class FeedHudSystem : ModSystem
    {
        // ===== 조정하기 쉬운 값들 =====
        internal const string TexPath = "fisola/Content/Hud/";
        const float PanelWidthRatio = 0.78f;   // HUD가 화면 가로에서 차지하는 비율
        const float PanelHeightRatio = 0.62f;  // HUD가 화면 세로에서 차지하는 비율 (상한)
        const float DimAlpha = 0.5f;           // HUD 뒤 화면 어둡기

        // 왼쪽 버튼 칸 (HudFrame.png에 그려진 7칸). 어느 칸에 어떤 화면이 들어가는지는 각 화면의 Slot이 정합니다.
        static readonly Rectangle[] ButtonRects =
        {
            new Rectangle(202, 159, 82, 61),   // 1번 칸 (Slot 0): 먹이주기
            new Rectangle(199, 230, 84, 49),   // 2번 칸 (Slot 1): 소켓
            new Rectangle(200, 289, 83, 48),   // 3번 칸 (Slot 2): 형태 변환
            new Rectangle(201, 347, 81, 48),   // 4번 칸 (Slot 3): 유전자 변이
            new Rectangle(200, 405, 83, 49),   // 5번 칸 (Slot 4): 옷 갈아입히기
            new Rectangle(202, 464, 81, 49),   // 6번 칸 (Slot 5): 할루시네이션 퀘스트
            new Rectangle(203, 523, 80, 51),   // 7번 칸 (Slot 6): 언어 변경
        };

        // HUD 그림에서 실제로 보이는 영역 (화면 가운데 정렬용)
        const float VisX = 129, VisY = 80, VisW = 1802, VisH = 576;

        // ===== 상태 =====
        public static ModKeybind ToggleKey { get; private set; }

        static HudPage[] pages = Array.Empty<HudPage>();   // Slot 순서. 이 모드 안의 HudPage를 자동으로 모음
        static HudPage current;                            // 지금 열린 화면 (null = 아무것도 안 고름)
        static bool prevMouseDown;             // 이전 프레임의 마우스 왼쪽 버튼 상태
        static bool prevMouseRight;            // 이전 프레임의 마우스 오른쪽 버튼 상태

        static float scale;
        static Vector2 origin;

        static Asset<Texture2D> texFrame;

        // 각 화면에서 쓰는 값
        internal static float PanelScale => scale;

        public override void Load()
        {
            ToggleKey = KeybindLoader.RegisterKeybind(Mod, "FeedHud", "K");

            // HudPage를 상속한 클래스를 모두 찾아 Slot 순서로 등록
            pages = Mod.Code.GetTypes()
                .Where(t => t.IsSubclassOf(typeof(HudPage)) && !t.IsAbstract)
                .Select(t => (HudPage)Activator.CreateInstance(t, true))
                .Where(p => p.Slot >= 0 && p.Slot < ButtonRects.Length)
                .OrderBy(p => p.Slot)
                .ToArray();

            if (Main.dedServ)
                return;

            texFrame = Req("HudFrame");
            foreach (HudPage page in pages)
                page.Load();
        }

        internal static Asset<Texture2D> Req(string name) =>
            ModContent.Request<Texture2D>(TexPath + name, AssetRequestMode.ImmediateLoad);

        public override void Unload()
        {
            ToggleKey = null;
            texFrame = null;
            foreach (HudPage page in pages)
                page.Unload();
            pages = Array.Empty<HudPage>();
            current = null;
            MutationArt.Clear();
            WardrobeLayers.Clear();
        }

        static HudPage PageAt(int slot)
        {
            foreach (HudPage page in pages)
                if (page.Slot == slot)
                    return page;
            return null;
        }

        // HUD를 열 때 / 닫을 때 (FeedHudPlayer에서 호출)
        public static void OnOpen()
        {
            current = null;
            prevMouseDown = true;   // 열 때 이미 눌려 있던 버튼이 클릭으로 처리되지 않게
            prevMouseRight = true;
            foreach (HudPage page in pages)
                page.OnHudOpen();
        }

        public static void OnClose()
        {
            foreach (HudPage page in pages)
                page.OnHudClose();
        }

        static void SwitchTo(HudPage page)
        {
            current?.OnLeave();
            current = page;
            page.OnEnter();
            SoundEngine.PlaySound(SoundID.MenuTick);
        }

        // ===== 그리기 레이어 등록 =====
        public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
        {
            if (!Main.LocalPlayer.GetModPlayer<FeedHudPlayer>().HudOpen)
                return;

            // 핫바/인벤토리는 숨겨서 HUD 화면만 동작하게 함
            foreach (GameInterfaceLayer layer in layers)
            {
                if (layer.Name == "Vanilla: Inventory")
                    layer.Active = false;
            }

            int index = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
            if (index == -1)
                index = layers.Count;

            layers.Insert(index, new LegacyGameInterfaceLayer("fisola: FeedHud", () =>
            {
                DrawHud(Main.spriteBatch);
                return true;
            }, InterfaceScaleType.None));
        }

        // ===== 입력 처리 =====
        public override void UpdateUI(GameTime gameTime)
        {
            Player player = Main.LocalPlayer;
            FeedHudPlayer hp = player.GetModPlayer<FeedHudPlayer>();
            if (!hp.HudOpen)
                return;

            player.mouseInterface = true; // 마우스 클릭이 게임 쪽으로 새지 않게

            foreach (HudPage page in pages)
                page.UpdateAlways();

            // 마우스 버튼을 '누른 순간' / '뗀 순간'을 직접 계산
            bool down = Main.mouseLeft;
            bool rdown = Main.mouseRight;
            bool pressed = down && !prevMouseDown;
            bool released = !down && prevMouseDown;
            bool rpressed = rdown && !prevMouseRight;
            prevMouseDown = down;
            prevMouseRight = rdown;

            ComputeLayout();
            Point mouse = new Point(Main.mouseX, Main.mouseY);

            // 지금 열린 화면 (드래그·우클릭·휠·내용 클릭)
            current?.Update(player, new HudInput(mouse, pressed, released, rpressed));

            if (!pressed)
                return;

            // 왼쪽 버튼: 다른 화면으로 전환
            for (int i = 0; i < ButtonRects.Length; i++)
            {
                if (!Scaled(ButtonRects[i]).Contains(mouse))
                    continue;
                HudPage page = PageAt(i);
                if (page != null && page != current && page.IsUnlocked(player))
                    SwitchTo(page);
                return;
            }
        }

        // ===== 좌표 계산 =====
        static void ComputeLayout()
        {
            float sw = Main.screenWidth;
            float sh = Main.screenHeight;
            scale = Math.Min(sw * PanelWidthRatio / VisW, sh * PanelHeightRatio / VisH);
            origin = new Vector2(
                sw / 2f - (VisX + VisW / 2f) * scale,
                sh / 2f - (VisY + VisH / 2f) * scale);
        }

        // HUD 그림 좌표 -> 화면 좌표
        internal static Rectangle Scaled(Rectangle r) => new Rectangle(
            (int)(origin.X + r.X * scale),
            (int)(origin.Y + r.Y * scale),
            (int)(r.Width * scale),
            (int)(r.Height * scale));

        // ===== 그리기 =====
        static void DrawHud(SpriteBatch sb)
        {
            Player player = Main.LocalPlayer;
            FeedHudPlayer hp = player.GetModPlayer<FeedHudPlayer>();
            if (!hp.HudOpen || texFrame == null)
                return;

            ComputeLayout();
            Point mouse = new Point(Main.mouseX, Main.mouseY);
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            Rectangle pixelSrc = new Rectangle(0, 0, 1, 1);
            float textScale = Math.Max(0.65f, scale * 1.1f);
            string tip = null;

            // 뒤 화면 어둡게
            sb.Draw(pixel, new Rectangle(0, 0, Main.screenWidth, Main.screenHeight), pixelSrc, Color.Black * DimAlpha);

            // HUD 틀
            Texture2D frame = texFrame.Value;
            sb.Draw(frame, new Rectangle((int)origin.X, (int)origin.Y, (int)(frame.Width * scale), (int)(frame.Height * scale)), Color.White);

            // 왼쪽 버튼
            foreach (HudPage page in pages)
            {
                Rectangle r = Scaled(ButtonRects[page.Slot]);
                bool over = r.Contains(mouse);
                bool hover = over && page.IsUnlocked(player);   // 잠긴 칸은 밝아지지 않음
                bool selected = page == current;

                if (selected || hover)
                    sb.Draw(pixel, new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4), pixelSrc, Color.White * (selected ? 0.30f : 0.18f));

                page.DrawButtonIcon(sb, player, r, hover);
                if (over)
                    tip = page.ButtonTip(player);
            }

            // 지금 열린 화면의 내용
            current?.Draw(sb, player, mouse, textScale, ref tip);

            // 닫기 안내
            string keyName = L.T("key.none");
            if (ToggleKey != null)
            {
                var keys = ToggleKey.GetAssignedKeys();
                if (keys.Count > 0) keyName = keys[0];
            }
            FText.DrawBorderString(sb, L.F("hud.close", keyName),
                new Vector2(Main.screenWidth / 2f, origin.Y + (VisY + VisH) * scale + 12f),
                Color.White, textScale * 0.8f, 0.5f, 0f);

            if (tip != null)
                DrawTipBox(sb, tip, mouse, textScale * 0.85f);
        }

        // 여러 줄(\n) 툴팁을 어두운 배경 위에 그림
        internal static void DrawTipBox(SpriteBatch sb, string text, Point mouse, float textScale)
        {
            string[] lines = text.Split('\n');
            float lineH = FText.LineSpacing * textScale;
            float w = 0f;
            foreach (string line in lines)
                w = Math.Max(w, FText.Measure(line).X * textScale);
            float h = lines.Length * lineH;

            Vector2 pos = new Vector2(mouse.X + 18f, mouse.Y + 18f);
            if (pos.X + w + 12f > Main.screenWidth)
                pos.X = Main.screenWidth - w - 12f;
            if (pos.Y + h + 10f > Main.screenHeight)
                pos.Y = mouse.Y - h - 24f;

            sb.Draw(TextureAssets.MagicPixel.Value,
                new Rectangle((int)pos.X - 8, (int)pos.Y - 6, (int)w + 16, (int)h + 12),
                new Rectangle(0, 0, 1, 1), new Color(10, 20, 50) * 0.88f);

            for (int i = 0; i < lines.Length; i++)
            {
                Color c = i == 0 ? new Color(255, 230, 120) : Color.White;
                FText.DrawBorderString(sb, lines[i], new Vector2(pos.X, pos.Y + i * lineH), c, textScale);
            }
        }

        // 아이템 아이콘을 중심 기준으로, 긴 변이 size가 되도록 그립니다
        internal static void DrawItemIcon(SpriteBatch sb, int itemType, Vector2 center, float size, Color color)
        {
            Main.instance.LoadItem(itemType);
            Texture2D tex = TextureAssets.Item[itemType].Value;
            float s = size / Math.Max(tex.Width, tex.Height);
            sb.Draw(tex, center, null, color, 0f, tex.Size() / 2f, s, SpriteEffects.None, 0f);
        }
    }
}
