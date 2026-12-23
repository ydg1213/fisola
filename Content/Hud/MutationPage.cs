using fisola.Content.Locale;
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;

namespace fisola.Content.Hud
{
    // HUD 네 번째 버튼의 '유전자 변이' 화면. 좌표는 HudFrame.png(2048x768) 기준입니다.
    //  기본형을 포함한 모든 변이의 등신대가 가로로 나열되고, 클릭하면 그 모습으로 바뀝니다.
    //  (HUD 캐릭터와 대화창 위 캐릭터가 변이 그림으로 교체됨)
    internal sealed class MutationPage : HudPage
    {
        // ---- HudPage (FeedHudSystem이 부름) ----
        public override int Slot => 3;
        public override string ButtonTip(Player player) => L.T("hud.btn.mutation");
        public override void OnHudOpen() => Reset();
        public override void OnEnter() => Reset();
        public override void Update(Player player, HudInput input) => Update(player, input.Mouse, input.Pressed);
        public override void DrawButtonIcon(SpriteBatch sb, Player player, Rectangle button, bool hover) => DrawButtonIcon(sb, button, hover);

        // ===== 조정하기 쉬운 값들 =====
        const string HudPath = "fisola/Content/Hud/";
        const string FigurePath = "fisola/Content/Dialogue/Portraits/Sorrow";   // 등신대로 쓰는 기본 그림 (변이 그림은 이 이름 + Id)
        static readonly Rectangle Area = new Rectangle(323, 166, 1449, 408);     // 등신대 카드가 들어가는 영역
        const float CardW = 250f;          // 카드 하나의 가로 크기
        const float TextH = 86f;           // 카드 아래 글자 영역 높이

        static int scrollIndex;
        static string feedback = "";
        static bool feedbackGood;
        static int feedbackTimer;

        static float Scale => FeedHudSystem.PanelScale;

        static void Reset()
        {
            scrollIndex = 0;
            feedbackTimer = 0;
        }

        // ===== 좌표 =====
        static Rectangle AreaRect => FeedHudSystem.Scaled(Area);
        static int CardWidth => Math.Max(40, (int)(CardW * Scale));
        static int VisibleCards => Math.Max(1, AreaRect.Width / CardWidth);

        static Rectangle CardRect(int slot)   // slot = 화면에 보이는 순서
        {
            Rectangle a = AreaRect;
            int total = Math.Min(VisibleCards, Mutations.All.Length);
            int w = CardWidth;
            int left = a.X + (a.Width - w * total) / 2;     // 카드가 적을 때는 가운데 정렬
            return new Rectangle(left + slot * w + 4, a.Y, w - 8, a.Height);
        }

        static Rectangle FigureRect(Rectangle card) =>
            new Rectangle(card.X, card.Y, card.Width, card.Height - (int)(TextH * Scale));

        // ===== 입력 =====
        static void Update(Player player, Point mouse, bool pressed)
        {
            if (feedbackTimer > 0) feedbackTimer--;

            int maxScroll = Math.Max(0, Mutations.All.Length - VisibleCards);
            if (maxScroll > 0 && AreaRect.Contains(mouse))
            {
                int wheel = PlayerInput.ScrollWheelDeltaForUI;
                if (wheel != 0)
                {
                    scrollIndex = Math.Clamp(scrollIndex + (wheel > 0 ? -1 : 1), 0, maxScroll);
                    PlayerInput.ScrollWheelDeltaForUI = 0;
                }
            }
            scrollIndex = Math.Clamp(scrollIndex, 0, maxScroll);

            if (!pressed)
                return;

            MutationPlayer mp = player.GetModPlayer<MutationPlayer>();
            for (int slot = 0; slot < VisibleCards && scrollIndex + slot < Mutations.All.Length; slot++)
            {
                if (!CardRect(slot).Contains(mouse))
                    continue;

                Mutation m = Mutations.All[scrollIndex + slot];
                if (m.Id == mp.ActiveId)
                    return;

                if (!m.IsUnlocked(player))
                {
                    feedback = L.F("mut.locked", m.UnlockText);
                    feedbackGood = false;
                    feedbackTimer = 150;
                    SoundEngine.PlaySound(SoundID.MenuClose);
                    return;
                }

                if (mp.TrySelect(m))
                {
                    feedback = m.Id == "" ? L.T("mut.reverted") : L.F("mut.mutated", m.Name);
                    feedbackGood = true;
                    feedbackTimer = 150;
                    SoundEngine.PlaySound(SoundID.Item4);
                }
                return;
            }
        }

        // ===== 그리기 =====
        static void DrawButtonIcon(SpriteBatch sb, Rectangle button, bool hover)
        {
            Texture2D tex = MutationArt.LoadPlain(HudPath + "MutationIcon");
            if (tex == null)
                return;
            float size = button.Height * 0.95f * (hover ? 1.1f : 1f);
            float s = size / Math.Max(tex.Width, tex.Height);
            sb.Draw(tex, button.Center.ToVector2(), null, Color.White, 0f, tex.Size() / 2f, s, SpriteEffects.None, 0f);
        }

        public override void Draw(SpriteBatch sb, Player player, Point mouse, float textScale, ref string tip)
        {
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            Rectangle src = new Rectangle(0, 0, 1, 1);
            MutationPlayer mp = player.GetModPlayer<MutationPlayer>();
            Texture2D baseTex = MutationArt.LoadPlain(FigurePath);

            for (int slot = 0; slot < VisibleCards && scrollIndex + slot < Mutations.All.Length; slot++)
            {
                Mutation m = Mutations.All[scrollIndex + slot];
                Rectangle card = CardRect(slot);
                Rectangle fig = FigureRect(card);
                bool unlocked = m.IsUnlocked(player);
                bool current = m.Id == mp.ActiveId;
                bool hover = card.Contains(mouse);

                // 카드 배경
                Color bg = current ? new Color(255, 215, 90) * 0.20f : Color.White * (hover ? 0.12f : 0.06f);
                sb.Draw(pixel, card, src, bg);
                if (current)
                    DrawFrame(sb, pixel, card, new Color(255, 215, 90), 2);

                // 등신대 (잠겨 있으면 검은 실루엣)
                Texture2D tex = MutationArt.PickFor(m.Id, FigurePath, baseTex);
                if (tex != null)
                {
                    float s = Math.Min(fig.Height * 0.96f / tex.Height, fig.Width * 0.96f / tex.Width);
                    Color tint = unlocked ? Color.White : new Color(25, 30, 55);
                    sb.Draw(tex, new Vector2(fig.Center.X, fig.Bottom), null, tint, 0f,
                        new Vector2(tex.Width / 2f, tex.Height), s, SpriteEffects.None, 0f);
                }
                if (!unlocked)
                    FText.DrawBorderString(sb, L.T("common.locked"), fig.Center.ToVector2(), Color.White * 0.85f, textScale * 1.1f, 0.5f, 0.5f);

                // 이름과 상태
                float ty = fig.Bottom + 6f * Scale;
                FText.DrawBorderString(sb, m.Name, new Vector2(card.Center.X, ty), unlocked ? Color.White : Color.Gray,
                    textScale * 0.95f, 0.5f, 0f);

                string status = current ? L.T("mut.applied") : unlocked ? L.T("mut.click") : m.Progress(player);
                Color sc = current ? Color.Gold : unlocked ? new Color(150, 255, 170) : new Color(255, 160, 160);
                FText.DrawBorderString(sb, status, new Vector2(card.Center.X, ty + 30f * Scale), sc,
                    textScale * 0.75f, 0.5f, 0f);

                if (hover)
                {
                    tip = m.Name;
                    if (m.Desc.Length > 0) tip += "\n" + m.Desc;
                    if (!unlocked) tip += "\n" + L.F("mut.unlock", m.UnlockText + (m.Progress(player).Length > 0 ? $" ({m.Progress(player)})" : ""));
                }
            }

            // 스크롤 안내 (변이가 많아져서 한 화면에 안 들어갈 때)
            if (Mutations.All.Length > VisibleCards)
            {
                Rectangle a = AreaRect;
                FText.DrawBorderString(sb, L.F("common.scroll", scrollIndex + 1, Mutations.All.Length - VisibleCards + 1),
                    new Vector2(a.Right - 6f, a.Y - 4f), Color.White * 0.8f, textScale * 0.65f, 1f, 1f);
            }

            if (feedbackTimer > 0)
            {
                float fade = MathHelper.Clamp(feedbackTimer / 20f, 0f, 1f);
                Rectangle a = AreaRect;
                FText.DrawBorderString(sb, feedback, new Vector2(a.Center.X, a.Bottom + 8f * Scale),
                    (feedbackGood ? new Color(150, 255, 170) : new Color(255, 160, 160)) * fade, textScale * 0.9f, 0.5f, 0f);
            }
        }

        static void DrawFrame(SpriteBatch sb, Texture2D pixel, Rectangle r, Color c, int t)
        {
            Rectangle src = new Rectangle(0, 0, 1, 1);
            sb.Draw(pixel, new Rectangle(r.X, r.Y, r.Width, t), src, c);
            sb.Draw(pixel, new Rectangle(r.X, r.Bottom - t, r.Width, t), src, c);
            sb.Draw(pixel, new Rectangle(r.X, r.Y, t, r.Height), src, c);
            sb.Draw(pixel, new Rectangle(r.Right - t, r.Y, t, r.Height), src, c);
        }
    }
}
