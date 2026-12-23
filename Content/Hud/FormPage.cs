using fisola.Content.Locale;
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using fisola.Content.Skill;

namespace fisola.Content.Hud
{
    // HUD 세 번째 버튼의 '형태 변환' 화면. 좌표는 HudFrame.png(2048x768) 기준입니다.
    internal sealed class FormPage : HudPage
    {
        // ---- HudPage (FeedHudSystem이 부름) ----
        public override int Slot => 2;
        public override string ButtonTip(Player player) => L.T("hud.btn.form");
        public override void OnHudOpen() => Reset();
        public override void OnHudClose() => Reset();
        public override void Update(Player player, HudInput input) => Update(player, input.Mouse, input.Pressed);

        // ===== 조정하기 쉬운 값들 =====
        const string TexPath = "fisola/Content/Hud/";
        static readonly Rectangle CurrentBox = new Rectangle(323, 166, 278, 408);  // 현재 형태를 크게 보여주는 칸
        static readonly Rectangle CardBox = new Rectangle(611, 169, 1161, 403);    // 형태 카드 4장이 들어가는 칸
        const float CurrentScaleMul = 1.1f;

        static string[] Desc => new[] { L.T("form.desc.0"), L.T("form.desc.1"), L.T("form.desc.2"), L.T("form.desc.3") };   // 번역 표의 form.desc.번호

        static Asset<Texture2D>[] formTex;   // 0은 사용 안 함(검은 아이템 그림 사용)
        static int feedbackTimer;
        static string feedback = "";
        static bool feedbackGood;

        public override void Load()
        {
            formTex = new Asset<Texture2D>[4];
            formTex[1] = ModContent.Request<Texture2D>(TexPath + "FormGun", AssetRequestMode.ImmediateLoad);
            formTex[2] = ModContent.Request<Texture2D>(TexPath + "FormStaff", AssetRequestMode.ImmediateLoad);
            formTex[3] = ModContent.Request<Texture2D>(TexPath + "FormSummon", AssetRequestMode.ImmediateLoad);
        }

        public override void Unload() => formTex = null;
        static void Reset() => feedbackTimer = 0;

        static float Scale => FeedHudSystem.PanelScale;

        static Rectangle CardRect(int i)
        {
            Rectangle box = FeedHudSystem.Scaled(CardBox);
            int w = box.Width / 4;
            return new Rectangle(box.X + w * i + 6, box.Y, w - 12, box.Height);
        }

        // 형태 그림(정사각 영역에 맞춰서) 그리기
        static void DrawFormArt(SpriteBatch sb, SerpentFormKind kind, Rectangle area, Color color)
        {
            Texture2D tex;
            if (kind == SerpentFormKind.Sword)
            {
                int type = SerpentForm.ItemTypeOf(kind);
                Main.instance.LoadItem(type);
                tex = TextureAssets.Item[type].Value;
            }
            else
            {
                if (formTex == null) return;
                tex = formTex[(int)kind].Value;
            }

            float s = Math.Min(area.Width / (float)tex.Width, area.Height / (float)tex.Height);
            sb.Draw(tex, area.Center.ToVector2(), null, color, 0f, tex.Size() / 2f, s, SpriteEffects.None, 0f);
        }

        // ===== 입력 =====
        static void Update(Player player, Point mouse, bool pressed)
        {
            if (feedbackTimer > 0) feedbackTimer--;
            if (!pressed)
                return;

            for (int i = 0; i < 4; i++)
            {
                if (!CardRect(i).Contains(mouse))
                    continue;

                var kind = (SerpentFormKind)i;
                if (SerpentForm.Current(player) == kind)
                    return;

                bool ok = SerpentForm.TryChange(player, kind, out string message);
                feedback = message;
                feedbackGood = ok;
                feedbackTimer = 150;
                SoundEngine.PlaySound(ok ? SoundID.Item4 : SoundID.MenuClose);
                return;
            }
        }

        // ===== 그리기 =====
        public override void DrawButtonIcon(SpriteBatch sb, Player player, Rectangle button, bool hover)
        {
            int type = SerpentForm.ItemTypeOf(SerpentForm.Current(player));
            Main.instance.LoadItem(type);
            Texture2D tex = TextureAssets.Item[type].Value;
            float size = button.Height * 0.85f * (hover ? 1.1f : 1f);
            float s = size / Math.Max(tex.Width, tex.Height);
            sb.Draw(tex, button.Center.ToVector2(), null, Color.White, 0f, tex.Size() / 2f, s, SpriteEffects.None, 0f);
        }

        public override void Draw(SpriteBatch sb, Player player, Point mouse, float textScale, ref string tip)
        {
            if (formTex == null)
                return;

            SerpentFormKind current = SerpentForm.Current(player);
            bool has = SerpentForm.HasAny(player);
            bool canChange = SerpentForm.CanChange(player);

            // 왼쪽: 현재 형태
            Rectangle cur = FeedHudSystem.Scaled(CurrentBox);
            var curArt = new Rectangle(cur.X, cur.Y, cur.Width, (int)(cur.Height * 0.84f));
            DrawFormArt(sb, current, new Rectangle(curArt.X, curArt.Y, (int)(curArt.Width * CurrentScaleMul), (int)(curArt.Height * CurrentScaleMul)),
                has ? Color.White : Color.White * 0.4f);
            FText.DrawBorderString(sb, L.F("form.current", SerpentForm.Names[(int)current]),
                new Vector2(cur.Center.X, cur.Bottom - 22f * Scale), Color.Gold, textScale * 0.85f, 0.5f, 0.5f);

            // 안내 문구
            Rectangle cb = FeedHudSystem.Scaled(CardBox);
            string head = !has ? L.T("form.noSerpent")
                : canChange ? L.T("form.pick")
                : L.T("form.needPrefix");
            FText.DrawBorderString(sb, head, new Vector2(cb.Center.X, cb.Y + 16f * Scale),
                canChange ? Color.White : new Color(255, 150, 150), textScale * 0.82f, 0.5f, 0f);

            // 카드 4장
            for (int i = 0; i < 4; i++)
            {
                var kind = (SerpentFormKind)i;
                Rectangle r = CardRect(i);
                bool isCur = kind == current;
                bool hover = r.Contains(mouse);

                Color panel = isCur ? new Color(255, 215, 90) * 0.20f : hover ? Color.White * 0.14f : Color.White * 0.07f;
                sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(r.X, r.Y + (int)(46f * Scale), r.Width, r.Height - (int)(46f * Scale)),
                    new Rectangle(0, 0, 1, 1), panel);

                Color art = (isCur || canChange) ? Color.White : Color.White * 0.45f;
                var artArea = new Rectangle(r.X + (int)(r.Width * 0.08f), r.Y + (int)(r.Height * 0.15f), (int)(r.Width * 0.84f), (int)(r.Height * 0.50f));
                DrawFormArt(sb, kind, artArea, art);

                FText.DrawBorderString(sb, SerpentForm.Names[i], new Vector2(r.Center.X, r.Y + r.Height * 0.70f),
                    isCur ? Color.Gold : Color.White, textScale * 0.9f, 0.5f, 0.5f);
                FText.DrawBorderString(sb, L.F("form.topPrefix", SerpentForm.PrefixNames[i]), new Vector2(r.Center.X, r.Y + r.Height * 0.775f),
                    new Color(190, 215, 255), textScale * 0.68f, 0.5f, 0.5f);

                string[] lines = Desc[i].Split('\n');
                for (int l = 0; l < lines.Length; l++)
                    FText.DrawBorderString(sb, lines[l], new Vector2(r.Center.X, r.Y + r.Height * (0.845f + 0.065f * l)),
                        Color.White * 0.9f, textScale * 0.68f, 0.5f, 0.5f);

                string state = isCur ? L.T("form.state.current") : canChange ? L.T("form.state.click") : L.T("common.locked");
                FText.DrawBorderString(sb, state, new Vector2(r.Center.X, r.Bottom - 8f * Scale),
                    isCur ? Color.Gold : canChange ? new Color(150, 255, 170) : new Color(150, 160, 190), textScale * 0.72f, 0.5f, 1f);

                if (hover)
                    tip = SerpentForm.Names[i] + "\n" + Desc[i].Replace("\n", " · ");
            }

            // 변환 결과 문구
            if (feedbackTimer > 0)
            {
                float fade = MathHelper.Clamp(feedbackTimer / 20f, 0f, 1f);
                FText.DrawBorderString(sb, feedback, new Vector2(cb.Center.X, cb.Y + 40f * Scale),
                    (feedbackGood ? new Color(150, 255, 170) : new Color(255, 130, 130)) * fade, textScale * 0.9f, 0.5f, 0f);
            }
        }
    }
}
