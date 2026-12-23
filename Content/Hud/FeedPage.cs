using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using fisola.Content.Locale;

namespace fisola.Content.Hud
{
    // 1번 칸: 먹이주기 (캐릭터, 접시, 음식 목록, 먹는 모션)
    // 좌표는 모두 HudFrame.png(2048x768) 기준입니다.
    internal sealed class FeedPage : HudPage
    {
        public override int Slot => 0;

        // ===== 조정하기 쉬운 값들 =====
        const float PlateScaleMul = 1.4f;      // 접시 크기 배율 (1 = 예시품의 접시 칸 높이에 맞춤)
        const int ChewTicks = 40;              // 먹는 모션(볼 부풀림) 시간 (60 = 1초)
        const int HappyTicks = 30;             // 먹고 난 뒤 웃는 모션 시간
        const int PlateTicks = 50;             // 접시 위에 음식 아이콘이 떠 있는 시간

        static readonly Rectangle CharBox = new Rectangle(317, 374, 243, 224);  // 캐릭터 칸
        static readonly Rectangle PlateBox = new Rectangle(734, 334, 562, 84);  // 접시 칸
        static readonly Rectangle FoodBox = new Rectangle(565, 420, 895, 118);  // 음식 목록 칸
        static readonly Rectangle TitlePoint = new Rectangle(1100, 215, 0, 0);  // 공격력 증가율 글자 위치

        // 음식 목록 막대 안에서 각 음식 아이콘의 가로 위치 (0~1)
        static readonly float[] SlotFractions = { 0.29f, 0.505f, 0.72f };

        // 캐릭터 이미지 규격 (HudCharCalm/Chew/Happy.png 공통)
        const float CharAnchorX = 184, CharAnchorY = 384; // 캐릭터 하단 중앙 지점
        const float CharHeight = 360;                     // 캐릭터 본체 높이

        // ===== 상태 =====
        int eatTimer;
        int plateTimer;
        int plateFood = -1;
        int feedbackTimer;
        string feedbackText = "";

        Asset<Texture2D> texPlate, texFoodBar, texCalm, texChew, texHappy;

        public override void Load()
        {
            texPlate = FeedHudSystem.Req("HudPlate");
            texFoodBar = FeedHudSystem.Req("HudFoodBar");
            texCalm = FeedHudSystem.Req("HudCharCalm");
            texChew = FeedHudSystem.Req("HudCharChew");
            texHappy = FeedHudSystem.Req("HudCharHappy");
        }

        public override void Unload()
        {
            texPlate = texFoodBar = texCalm = texChew = texHappy = null;
        }

        public override void OnHudOpen()
        {
            eatTimer = 0;
            plateTimer = 0;
            plateFood = -1;
            feedbackTimer = 0;
        }

        public override void OnHudClose()
        {
            eatTimer = 0;
            plateTimer = 0;
            plateFood = -1;
        }

        public override string ButtonTip(Player player) => L.T("hud.btn.feed");

        public override void UpdateAlways()
        {
            if (eatTimer > 0) eatTimer--;
            if (plateTimer > 0) plateTimer--;
            if (feedbackTimer > 0) feedbackTimer--;
        }

        // 음식 아이콘 클릭
        public override void Update(Player player, HudInput input)
        {
            if (!input.Pressed || eatTimer > 0)
                return;
            for (int i = 0; i < FeedFoods.All.Length; i++)
            {
                if (!SlotRect(i).Contains(input.Mouse))
                    continue;
                TryFeedSlot(player.GetModPlayer<FeedHudPlayer>(), i);
                return;
            }
        }

        void TryFeedSlot(FeedHudPlayer hp, int index)
        {
            if (hp.GetFed(index) >= FeedFoods.MaxPerFood)
            {
                Fail(L.F("hud.feed.max", FeedFoods.MaxPerFood));
                return;
            }
            if (!hp.TryFeed(index))
            {
                Fail(L.T("hud.feed.none"));
                return;
            }

            eatTimer = ChewTicks + HappyTicks;
            plateTimer = PlateTicks;
            plateFood = index;
            feedbackTimer = 0;
            SoundEngine.PlaySound(SoundID.Item2); // 먹는 소리
        }

        void Fail(string text)
        {
            feedbackText = text;
            feedbackTimer = 90;
            SoundEngine.PlaySound(SoundID.MenuClose);
        }

        // ===== 좌표 =====
        Rectangle BarRect()
        {
            Rectangle box = FeedHudSystem.Scaled(FoodBox);
            Texture2D tex = texFoodBar.Value;
            float h = box.Height;
            float w = h * tex.Width / tex.Height;
            if (w > box.Width)
            {
                w = box.Width;
                h = w * tex.Height / tex.Width;
            }
            return new Rectangle((int)(box.Center.X - w / 2f), (int)(box.Center.Y - h / 2f), (int)w, (int)h);
        }

        Rectangle SlotRect(int index)
        {
            Rectangle bar = BarRect();
            int size = (int)(bar.Height * 0.55f);
            int cx = (int)(bar.X + bar.Width * SlotFractions[index]);
            int cy = (int)(bar.Y + bar.Height * 0.44f);
            return new Rectangle(cx - size / 2, cy - size / 2, size, size);
        }

        // ===== 그리기 =====
        public override void DrawButtonIcon(SpriteBatch sb, Player player, Rectangle button, bool hover)
        {
            FeedHudSystem.DrawItemIcon(sb, FeedFoods.ShrimpItemId, button.Center.ToVector2(), button.Height * 0.78f * (hover ? 1.1f : 1f), Color.White);
        }

        public override void Draw(SpriteBatch sb, Player player, Point mouse, float textScale, ref string tip)
        {
            FeedHudPlayer hp = player.GetModPlayer<FeedHudPlayer>();
            float scale = FeedHudSystem.PanelScale;

            // 캐릭터 (평소: 평온 가운데 / 먹는 중: 볼 부풀림 -> 웃는 얼굴)
            Texture2D charTex = eatTimer > HappyTicks ? texChew.Value : eatTimer > 0 ? texHappy.Value : texCalm.Value;

            // 유전자 변이 중이면 HudCharCalmPredator.png 같은 변이 그림으로 교체 (없으면 기본 그림)
            string charName = eatTimer > HappyTicks ? "HudCharChew" : eatTimer > 0 ? "HudCharHappy" : "HudCharCalm";
            charTex = WardrobeLayers.Base(FeedHudSystem.TexPath + charName, MutationArt.Pick(FeedHudSystem.TexPath + charName, charTex, player));

            Rectangle cb = FeedHudSystem.Scaled(CharBox);
            float cs = cb.Height / CharHeight;
            Vector2 charPos = new Vector2(cb.Center.X - CharAnchorX * cs, cb.Bottom - CharAnchorY * cs);
            sb.Draw(charTex, charPos, null, Color.White, 0f, Vector2.Zero, cs, SpriteEffects.None, 0f);

            // 입은 옷 겹치기 (변이 중이면 HudCharCalmPredatorKnit.png처럼 변이용 옷 그림)
            WardrobeLayers.Draw(sb, FeedHudSystem.TexPath + charName, charPos, Color.White, Vector2.Zero, cs);

            // 접시
            Rectangle pb = FeedHudSystem.Scaled(PlateBox);
            Texture2D plateTex = texPlate.Value;
            float ph = pb.Height * PlateScaleMul;
            float pw = ph * plateTex.Width / plateTex.Height;
            Rectangle plateRect = new Rectangle((int)(pb.Center.X - pw / 2f), (int)(pb.Center.Y - ph / 2f), (int)pw, (int)ph);
            sb.Draw(plateTex, plateRect, Color.White);

            // 접시 위에 잠시 뜨는 음식 아이콘
            if (plateTimer > 0 && plateFood >= 0)
            {
                float t = PlateTicks - plateTimer;
                float pop = 0.6f + 0.4f * MathHelper.Clamp(t / 8f, 0f, 1f);
                float fade = MathHelper.Clamp(plateTimer / 12f, 0f, 1f);
                Vector2 c = new Vector2(plateRect.Center.X, plateRect.Center.Y - plateRect.Height * 0.04f);
                FeedHudSystem.DrawItemIcon(sb, FeedFoods.All[plateFood].ItemType, c, plateRect.Height * 0.62f * pop, Color.White * fade);
            }

            // 음식 목록
            Rectangle bar = BarRect();
            sb.Draw(texFoodBar.Value, bar, Color.White);

            for (int i = 0; i < FeedFoods.All.Length; i++)
            {
                FeedFood food = FeedFoods.All[i];
                Rectangle sr = SlotRect(i);
                bool hover = sr.Contains(mouse);
                int fed = hp.GetFed(i);
                int have = player.CountItem(food.ItemType);
                bool maxed = fed >= FeedFoods.MaxPerFood;

                Color color = (have > 0 && !maxed) ? Color.White : Color.White * 0.45f;
                float size = sr.Height * 0.9f * (hover && eatTimer <= 0 ? 1.12f : 1f);
                FeedHudSystem.DrawItemIcon(sb, food.ItemType, sr.Center.ToVector2(), size, color);

                string count = maxed ? "MAX" : $"{fed}/{FeedFoods.MaxPerFood}";
                FText.DrawBorderString(sb, count,
                    new Vector2(sr.Center.X, bar.Y + bar.Height * 0.80f),
                    maxed ? Color.Gold : Color.White, textScale * 0.8f, 0.5f, 0.5f);

                if (hover)
                    tip = L.F("hud.feed.have", food.Name, have);
            }

            // 현재 공격력 증가율
            int maxTotal = FeedFoods.All.Length * FeedFoods.MaxPerFood;
            Vector2 title = FeedHudSystem.Scaled(TitlePoint).Location.ToVector2();
            FText.DrawBorderString(sb, L.F("hud.feed.damage", (int)Math.Round(hp.DamageBonus * 100f)),
                title, Color.White, textScale * 1.25f, 0.5f, 0.5f);
            FText.DrawBorderString(sb, L.F("hud.feed.count", hp.TotalFed, maxTotal),
                title + new Vector2(0f, 34f * scale), new Color(200, 230, 255), textScale * 0.85f, 0.5f, 0.5f);

            // 실패 안내 문구
            if (feedbackTimer > 0)
            {
                float fade = MathHelper.Clamp(feedbackTimer / 20f, 0f, 1f);
                FText.DrawBorderString(sb, feedbackText,
                    new Vector2(plateRect.Center.X, plateRect.Top - 14f * scale),
                    new Color(255, 130, 130) * fade, textScale * 0.9f, 0.5f, 1f);
            }
        }
    }
}
