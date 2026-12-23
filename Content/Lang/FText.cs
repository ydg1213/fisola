using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.UI;
using Terraria.ModLoader;
using Terraria.UI;

namespace fisola.Content.Locale
{
    // ================================================================
    //  모드 전용 글꼴
    //   - 게임 기본 글꼴로 그릴 수 있는 글자는 그대로 기본 글꼴로 그립니다. (한글 패치가 있으면 한국어도 기본 글꼴)
    //   - 기본 글꼴에 없는 글자(한글·일본어·중국어 등)가 섞여 있으면 모드에 들어 있는 글꼴 그림
    //     (Content/Lang/FontAtlas.png + FontAtlas.txt)으로 그립니다.
    //   - 글꼴 그림은 Noto Sans 글꼴(SIL Open Font License)로 만들었습니다. 라이선스: Content/Lang/OFL.txt
    // ================================================================
    public static class FText
    {
        const string AtlasPath = "fisola/Content/Lang/FontAtlas";
        const string MetricsPath = "Content/Lang/FontAtlas.txt";
        public static float SizeMul = 1f;          // 모드 글꼴 크기 배율 (기본 글꼴보다 커 보이면 줄이세요)
        const float ShadowSpread = 1.5f;            // 테두리 두께 (게임 기본 테두리와 같은 값)

        struct Glyph
        {
            public Rectangle Src;
            public Vector2 Offset;
            public float Advance;
        }

        static Asset<Texture2D> atlas;
        static Dictionary<char, Glyph> glyphs;
        static float atlasLine = 1f;

        static DynamicSpriteFont Vanilla => FontAssets.MouseText.Value;

        internal static void Load(Mod mod)
        {
            glyphs = new Dictionary<char, Glyph>();
            try
            {
                if (!mod.FileExists(MetricsPath))
                    return;
                string[] lines = Encoding.UTF8.GetString(mod.GetFileBytes(MetricsPath)).Split('\n');
                string[] head = lines[0].Trim().Split(' ');
                atlasLine = float.Parse(head[0], CultureInfo.InvariantCulture);
                for (int i = 1; i < lines.Length; i++)
                {
                    string[] v = lines[i].Trim().Split(' ');
                    if (v.Length < 8)
                        continue;
                    float f(int k) => float.Parse(v[k], CultureInfo.InvariantCulture);
                    glyphs[(char)int.Parse(v[0])] = new Glyph
                    {
                        Src = new Rectangle((int)f(1), (int)f(2), (int)f(3), (int)f(4)),
                        Offset = new Vector2(f(5), f(6)),
                        Advance = f(7),
                    };
                }
                atlas = ModContent.Request<Texture2D>(AtlasPath, AssetRequestMode.AsyncLoad);
            }
            catch (Exception e)
            {
                mod.Logger.Warn("모드 글꼴을 읽지 못했습니다: " + e.Message);
                glyphs = null;
            }
        }

        internal static void Unload()
        {
            atlas = null;
            glyphs = null;
            Toasts.Clear();
        }

        static bool AtlasReady => glyphs != null && glyphs.Count > 0 && atlas != null && atlas.IsLoaded;

        // 게임 기본 글꼴로 이 문장을 전부 그릴 수 있는가
        public static bool VanillaCanDraw(string text)
        {
            if (Main.dedServ || string.IsNullOrEmpty(text))
                return true;
            DynamicSpriteFont font = Vanilla;
            foreach (char c in text)
                if (c >= ' ' && !font.IsCharacterSupported(c))
                    return false;
            return true;
        }

        // 이 문장을 모드 글꼴로 그려야 하는가
        public static bool NeedsAtlas(string text) => AtlasReady && !VanillaCanDraw(text);

        public static float LineSpacing => Vanilla.LineSpacing;
        static float AtlasScale => Vanilla.LineSpacing / atlasLine * SizeMul;

        // ===== 크기 재기 =====
        public static Vector2 Measure(string text) => Measure(text, NeedsAtlas(text));

        public static Vector2 Measure(string text, bool useAtlas)
        {
            if (!useAtlas || !AtlasReady)
                return Vanilla.MeasureString(text);

            float w = 0f, maxW = 0f;
            int lines = 1;
            foreach (char c in text)
            {
                if (c == '\n')
                {
                    maxW = Math.Max(maxW, w);
                    w = 0f;
                    lines++;
                    continue;
                }
                w += Advance(c);
            }
            return new Vector2(Math.Max(maxW, w), lines * LineSpacing);
        }

        static float Advance(char c)
        {
            if (glyphs.TryGetValue(c, out Glyph g))
                return g.Advance * AtlasScale;
            if (Vanilla.IsCharacterSupported(c))
                return Vanilla.MeasureString(c.ToString()).X;
            return 0f;
        }

        // ===== 그리기 =====
        // origin은 XNA DrawString과 같이 '배율 적용 전' 글자 좌표입니다.
        public static void DrawString(SpriteBatch sb, string text, Vector2 pos, Color color, float scale, Vector2 origin, bool useAtlas)
        {
            if (!useAtlas || !AtlasReady)
            {
                sb.DrawString(Vanilla, text, pos, color, 0f, origin, scale, SpriteEffects.None, 0f);
                return;
            }

            Texture2D tex = atlas.Value;
            float s = AtlasScale * scale;
            Vector2 start = pos - origin * scale;
            float x = start.X, y = start.Y;
            foreach (char c in text)
            {
                if (c == '\n')
                {
                    x = start.X;
                    y += LineSpacing * scale;
                    continue;
                }
                if (glyphs.TryGetValue(c, out Glyph g))
                {
                    if (g.Src.Width > 0)
                        sb.Draw(tex, new Vector2(x, y) + g.Offset * s, g.Src, color, 0f, Vector2.Zero, s, SpriteEffects.None, 0f);
                    x += g.Advance * s;
                }
                else if (Vanilla.IsCharacterSupported(c))
                {
                    string one = c.ToString();
                    sb.DrawString(Vanilla, one, new Vector2(x, y), color, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
                    x += Vanilla.MeasureString(one).X * scale;
                }
            }
        }

        public static void DrawString(SpriteBatch sb, string text, Vector2 pos, Color color, float scale = 1f) =>
            DrawString(sb, text, pos, color, scale, Vector2.Zero, NeedsAtlas(text));

        // Utils.DrawBorderString과 같은 사용법 (검은 테두리 + 글자). 기본 글꼴로 그릴 수 있으면 원래 함수를 그대로 씀
        public static Vector2 DrawBorderString(SpriteBatch sb, string text, Vector2 pos, Color color,
            float scale = 1f, float anchorx = 0f, float anchory = 0f, int maxCharactersDisplayed = -1)
        {
            if (text == null)
                return Vector2.Zero;
            if (!NeedsAtlas(text))
                return Utils.DrawBorderString(sb, text, pos, color, scale, anchorx, anchory, maxCharactersDisplayed);

            if (maxCharactersDisplayed >= 0 && text.Length > maxCharactersDisplayed)
                text = text.Substring(0, maxCharactersDisplayed);

            Vector2 size = Measure(text, true);
            Vector2 origin = new Vector2(anchorx, anchory) * size;
            Color shadow = new Color(0, 0, 0, color.A);
            DrawString(sb, text, pos + new Vector2(-ShadowSpread, 0f), shadow, scale, origin, true);
            DrawString(sb, text, pos + new Vector2(ShadowSpread, 0f), shadow, scale, origin, true);
            DrawString(sb, text, pos + new Vector2(0f, -ShadowSpread), shadow, scale, origin, true);
            DrawString(sb, text, pos + new Vector2(0f, ShadowSpread), shadow, scale, origin, true);
            DrawString(sb, text, pos, color, scale, origin, true);
            return size * scale;
        }

        // ===== 아이템 툴팁 =====
        // 툴팁 줄 중 하나라도 기본 글꼴로 못 그리면, 툴팁 전체(배경 포함)를 모드 글꼴로 직접 그립니다.
        public static bool TooltipNeedsAtlas(ReadOnlyCollection<TooltipLine> lines)
        {
            if (!AtlasReady)
                return false;
            foreach (TooltipLine line in lines)
                if (!VanillaCanDraw(line.Text))
                    return true;
            return false;
        }

        public static void DrawTooltip(SpriteBatch sb, ReadOnlyCollection<TooltipLine> lines, int x, int y, int rare)
        {
            float w = 0f, h = 0f;
            var sizes = new Vector2[lines.Count];
            for (int i = 0; i < lines.Count; i++)
            {
                sizes[i] = Measure(lines[i].Text);
                w = Math.Max(w, sizes[i].X);
                h += sizes[i].Y;
            }

            float screenW = Main.screenWidth / Main.UIScale;
            float screenH = Main.screenHeight / Main.UIScale;
            if (x + w + 4f > screenW) x = (int)(screenW - w - 4f);
            if (y + h + 4f > screenH) y = (int)(screenH - h - 4f);

            if (Main.SettingsEnabled_OpaqueBoxBehindTooltips)
                Utils.DrawInvBG(sb, new Rectangle(x - 10, y - 10, (int)w + 20, (int)h + 20), new Color(23, 25, 81, 255) * 0.925f);

            float bright = Main.mouseTextColor / 255f;
            float yy = y;
            for (int i = 0; i < lines.Count; i++)
            {
                TooltipLine line = lines[i];
                Color c = line.OverrideColor ?? (line.Name == "ItemName" ? ItemRarity.GetColor(rare) : Color.White);
                c = new Color((byte)(c.R * bright), (byte)(c.G * bright), (byte)(c.B * bright), (byte)Main.mouseTextColor);
                DrawBorderString(sb, line.Text, new Vector2(x, yy), c);
                yy += sizes[i].Y;
            }
        }

        // ===== 채팅 알림 =====
        // 기본 글꼴로 그릴 수 있으면 채팅창에, 아니면 채팅창 자리 위쪽에 모드 글꼴로 잠시 띄웁니다.
        public static void Chat(string text, Color color)
        {
            if (Main.dedServ)
                return;
            if (!NeedsAtlas(text))
            {
                Main.NewText(text, color);
                return;
            }
            Toasts.Add((text, color, ToastTicks));
            if (Toasts.Count > MaxToasts)
                Toasts.RemoveAt(0);
        }

        internal const int ToastTicks = 60 * 8;
        const int MaxToasts = 6;
        internal static readonly List<(string text, Color color, int timer)> Toasts = new List<(string, Color, int)>();
    }

    public class FTextToastSystem : ModSystem
    {
        public override void UpdateUI(GameTime gameTime)
        {
            for (int i = FText.Toasts.Count - 1; i >= 0; i--)
            {
                var t = FText.Toasts[i];
                t.timer--;
                if (t.timer <= 0)
                    FText.Toasts.RemoveAt(i);
                else
                    FText.Toasts[i] = t;
            }
        }

        public override void OnWorldUnload() => FText.Toasts.Clear();

        public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
        {
            if (FText.Toasts.Count == 0)
                return;
            int index = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
            if (index == -1)
                index = layers.Count;
            layers.Insert(index, new LegacyGameInterfaceLayer("fisola: Notices", () =>
            {
                float uiH = Main.screenHeight / Main.UIScale;
                float line = FText.LineSpacing;
                int n = FText.Toasts.Count;
                for (int i = 0; i < n; i++)
                {
                    var t = FText.Toasts[i];
                    float fade = MathHelper.Clamp(t.timer / 40f, 0f, 1f);
                    float y = uiH - 70f - (n - i) * line - (Main.drawingPlayerChat ? 180f : 0f);
                    FText.DrawBorderString(Main.spriteBatch, t.text, new Vector2(88f, y), t.color * fade);
                }
                return true;
            }, InterfaceScaleType.UI));
        }
    }
}
