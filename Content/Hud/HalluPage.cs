using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using fisola.Content.Hallucination;
using fisola.Content.Hallucination.Restore;
using fisola.Content.Hallucination.Ouro;
using fisola.Content.Hallucination.Sea;
using fisola.Content.Locale;

namespace fisola.Content.Hud
{
    // HUD 여섯 번째 버튼의 '할루시네이션' 퀘스트 화면. 할루와 처음 대화한 뒤부터 열립니다.
    // 좌표는 HudFrame.png(2048x768) 기준입니다.
    internal sealed class HalluPage : HudPage
    {
        // ---- HudPage (FeedHudSystem이 부름) ----
        public override int Slot => 5;
        public override bool IsUnlocked(Player player) => Unlocked(player);
        public override string ButtonTip(Player player) => Unlocked(player) ? L.T("hud.btn.hallu") : L.T("hud.btn.locked");
        public override void DrawButtonIcon(SpriteBatch sb, Player player, Rectangle button, bool hover) =>
            DrawButtonIcon(sb, button, hover, Unlocked(player), player.GetModPlayer<HalluPlayer>().Cleared);
        public override void Draw(SpriteBatch sb, Player player, Point mouse, float textScale, ref string tip) => Draw(sb, player, mouse, textScale);

        const string IconPath = "fisola/Content/Hud/HaluQuestIcon";
        const string PortraitCalm = "fisola/Content/Dialogue/Portraits/HaluCalm";
        const string PortraitSmile = "fisola/Content/Dialogue/Portraits/HaluSmile";
        static readonly Rectangle Area = new Rectangle(323, 166, 1449, 408);
        const float PortraitWidthRatio = 0.22f;   // 왼쪽 초상화 칸이 차지하는 비율

        static Asset<Texture2D> icon, calm, smile, asmo, alt;

        static float Scale => FeedHudSystem.PanelScale;

        public static bool Unlocked(Player p) => p.GetModPlayer<HalluPlayer>().Talked;

        public override void Load()
        {
            icon = Req(IconPath);
            calm = Req(PortraitCalm);
            smile = Req(PortraitSmile);
            asmo = Req("fisola/Content/Dialogue/Portraits/Asmodeius");
            alt = Req("fisola/Content/Dialogue/Portraits/Altlinde");
        }

        static Asset<Texture2D> Req(string path) =>
            ModContent.HasAsset(path) ? ModContent.Request<Texture2D>(path, AssetRequestMode.AsyncLoad) : null;

        public override void Unload()
        {
            icon = calm = smile = asmo = alt = null;
        }

        static void DrawButtonIcon(SpriteBatch sb, Rectangle button, bool hover, bool unlocked, bool cleared)
        {
            if (icon == null || !icon.IsLoaded)
                return;
            if (SeaQuest.Open(Main.LocalPlayer))   // 가장 나중 퀘스트의 완료 여부로 표시
                cleared = SeaQuest.FourthDone(Main.LocalPlayer);
            else if (OuroQuest.Open(Main.LocalPlayer))
                cleared = OuroQuest.Done(Main.LocalPlayer);
            else if (GiftQuest.Started(Main.LocalPlayer))
                cleared = GiftQuest.Done(Main.LocalPlayer);
            else if (RestoreQuest.Started(Main.LocalPlayer))
                cleared = RestoreQuest.Done(Main.LocalPlayer);
            Texture2D tex = icon.Value;
            float size = button.Height * 0.9f * (hover && unlocked ? 1.1f : 1f);
            float s = size / Math.Max(tex.Width, tex.Height);
            Color c = !unlocked ? new Color(60, 60, 70) * 0.8f : cleared ? new Color(255, 225, 140) : Color.White;
            sb.Draw(tex, button.Center.ToVector2(), null, c, 0f, tex.Size() / 2f, s, SpriteEffects.None, 0f);
        }

        static void Draw(SpriteBatch sb, Player player, Point mouse, float textScale)
        {
            if (SeaQuest.Open(player))
            {
                if (SeaQuest.ThirdDone(player)) DrawFourth(sb, player, textScale);
                else DrawThird(sb, player, textScale);
                return;
            }
            if (OuroQuest.Open(player))
            {
                DrawOuro(sb, player, textScale);
                return;
            }
            if (GiftQuest.Started(player))
            {
                DrawGift(sb, player, textScale);
                return;
            }
            if (RestoreQuest.Started(player))
            {
                DrawRestore(sb, player, textScale);
                return;
            }
            HalluPlayer hp = player.GetModPlayer<HalluPlayer>();
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            Rectangle one = new Rectangle(0, 0, 1, 1);
            Rectangle a = FeedHudSystem.Scaled(Area);
            float sc = Scale;

            // ---- 왼쪽: 할루 초상화 (완료 후에는 미소) ----
            Rectangle pr = new Rectangle(a.X, a.Y, (int)(a.Width * PortraitWidthRatio), a.Height);
            sb.Draw(pixel, pr, one, new Color(10, 30, 45) * 0.55f);
            Asset<Texture2D> portrait = hp.Cleared ? smile : calm;
            if (portrait != null && portrait.IsLoaded)
            {
                Texture2D t = portrait.Value;
                float s = Math.Min((pr.Height - 8f * sc) / t.Height, (pr.Width - 8f * sc) / t.Width);
                sb.Draw(t, new Vector2(pr.Center.X, pr.Bottom - 4f * sc), null, Color.White, 0f, new Vector2(t.Width / 2f, t.Height), s, SpriteEffects.None, 0f);
            }

            // ---- 오른쪽: 퀘스트 내용 ----
            float x = pr.Right + 24f * sc;
            float y = a.Y + 8f * sc;
            float right = a.Right - 10f * sc;

            FText.DrawBorderString(sb, L.T("hallu.title"), new Vector2(x, y), new Color(130, 235, 255), textScale * 1.35f);
            FText.DrawBorderString(sb, hp.Cleared ? L.T("hallu.done") : L.T("hallu.sub"), new Vector2(right, y + 10f * sc),
                hp.Cleared ? new Color(255, 220, 120) : new Color(180, 205, 230), textScale * 0.8f, 1f, 0f);
            y += FText.LineSpacing * textScale * 1.35f + 6f * sc;
            sb.Draw(pixel, new Rectangle((int)x, (int)y, (int)(right - x), Math.Max(1, (int)(2f * sc))), one, new Color(90, 220, 240) * 0.5f);
            y += 12f * sc;

            float lineH = FText.LineSpacing * textScale * 1.02f;
            Step(sb, ref y, x, lineH, textScale, true, L.T("hallu.step.talk"), null);
            Step(sb, ref y, x, lineH, textScale, hp.CraftedHead, L.T("hallu.step.head"), Recipe(player, "hallu.recipe.head", SingularityStats.HeadCost));
            Step(sb, ref y, x, lineH, textScale, hp.CraftedBody, L.T("hallu.step.body"), Recipe(player, "hallu.recipe.body", SingularityStats.BodyCost));
            Step(sb, ref y, x, lineH, textScale, hp.CraftedLegs, L.T("hallu.step.legs"), Recipe(player, "hallu.recipe.legs", SingularityStats.LegsCost));

            // ---- 아래: 안내 ----
            string hint = hp.Cleared ? L.T("dlg.Halu_Clear.0") : L.T("hallu.station") + "  ·  " + L.T("hallu.hint.moon");
            FText.DrawBorderString(sb, hint, new Vector2(x, a.Bottom - 8f * sc), hp.Cleared ? new Color(175, 238, 255) : new Color(170, 190, 215),
                textScale * 0.72f, 0f, 1f);
        }

        // ---- 복구 퀘스트 (결말에서 슬롭 / 숭배를 고른 뒤 피솔라에게 받음) ----
        static void DrawRestore(SpriteBatch sb, Player player, float textScale)
        {
            RestoreQuest q = RestoreQuest.Current(player);
            bool done = q.IsDone(player);
            int have = done ? RestoreQuest.Needed : q.CountHave(player);
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            Rectangle one = new Rectangle(0, 0, 1, 1);
            Rectangle a = FeedHudSystem.Scaled(Area);
            float sc = Scale;

            // 왼쪽: 할루 초상화 (사라진 동안에는 흐릿하게)
            Rectangle pr = new Rectangle(a.X, a.Y, (int)(a.Width * PortraitWidthRatio), a.Height);
            sb.Draw(pixel, pr, one, new Color(10, 30, 45) * 0.55f);
            Asset<Texture2D> portrait = done ? smile : calm;
            if (portrait != null && portrait.IsLoaded)
            {
                Texture2D t = portrait.Value;
                float s = Math.Min((pr.Height - 8f * sc) / t.Height, (pr.Width - 8f * sc) / t.Width);
                Color c = done ? Color.White : new Color(120, 150, 180) * 0.35f;
                sb.Draw(t, new Vector2(pr.Center.X, pr.Bottom - 4f * sc), null, c, 0f, new Vector2(t.Width / 2f, t.Height), s, SpriteEffects.None, 0f);
            }

            // 오른쪽: 퀘스트 내용
            float x = pr.Right + 24f * sc;
            float y = a.Y + 8f * sc;
            float right = a.Right - 10f * sc;

            FText.DrawBorderString(sb, L.T(q.Key + ".title"), new Vector2(x, y), new Color(130, 235, 255), textScale * 1.35f);
            FText.DrawBorderString(sb, done ? L.T("hallu.done") : L.T("hallu.sub"), new Vector2(right, y + 10f * sc),
                done ? new Color(255, 220, 120) : new Color(180, 205, 230), textScale * 0.8f, 1f, 0f);
            y += FText.LineSpacing * textScale * 1.35f + 6f * sc;
            sb.Draw(pixel, new Rectangle((int)x, (int)y, (int)(right - x), Math.Max(1, (int)(2f * sc))), one, new Color(90, 220, 240) * 0.5f);
            y += 12f * sc;

            float lineH = FText.LineSpacing * textScale * 1.02f;
            Step(sb, ref y, x, lineH, textScale, true, L.T("restore.step.talk"), null);
            Step(sb, ref y, x, lineH, textScale, have >= RestoreQuest.Needed, L.F(q.Key + ".step.collect", RestoreQuest.Needed),
                L.F("restore.have", have, RestoreQuest.Needed));
            Step(sb, ref y, x, lineH, textScale, done, L.T("restore.step.meet"), null);

            // 아래: 안내 (Boss Checklist가 없으면 경고)
            string hint; Color hc;
            if (done) { hint = L.T(q.Key + ".done"); hc = new Color(175, 238, 255); }
            else if (!BossTier.Installed) { hint = L.T("restore.noChecklist"); hc = new Color(255, 140, 120); }
            else { hint = L.F("restore.hint", RestoreQuest.DropAmount); hc = new Color(170, 190, 215); }
            FText.DrawBorderString(sb, hint, new Vector2(x, a.Bottom - 8f * sc), hc, textScale * 0.72f, 0f, 1f);
        }

        // ---- 선물 퀘스트 [첫 계단] ----
        static void DrawGift(SpriteBatch sb, Player player, float textScale)
        {
            bool done = GiftQuest.Done(player);
            bool made = done || GiftQuest.Made(player) || player.HasItem(ModContent.ItemType<FirstStep>());
            int souls = Math.Min(player.CountItem(ModContent.ItemType<HumanSoul>()), GiftQuest.SoulCost);
            int wishes = Math.Min(player.CountItem(ModContent.ItemType<MachineWish>()), GiftQuest.WishCost);
            bool brain = player.HasItem(ItemID.BrainOfConfusion) || player.CountItem(ItemID.TissueSample, GiftQuest.TissueCost) >= GiftQuest.TissueCost;
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            Rectangle one = new Rectangle(0, 0, 1, 1);
            Rectangle a = FeedHudSystem.Scaled(Area);
            float sc = Scale;

            // 왼쪽: 할루 초상화 (선물 후 미소)
            Rectangle pr = new Rectangle(a.X, a.Y, (int)(a.Width * PortraitWidthRatio), a.Height);
            sb.Draw(pixel, pr, one, new Color(10, 30, 45) * 0.55f);
            Asset<Texture2D> portrait = done ? smile : calm;
            if (portrait != null && portrait.IsLoaded)
            {
                Texture2D t = portrait.Value;
                float s = Math.Min((pr.Height - 8f * sc) / t.Height, (pr.Width - 8f * sc) / t.Width);
                sb.Draw(t, new Vector2(pr.Center.X, pr.Bottom - 4f * sc), null, Color.White, 0f, new Vector2(t.Width / 2f, t.Height), s, SpriteEffects.None, 0f);
            }

            float x = pr.Right + 24f * sc;
            float y = a.Y + 8f * sc;
            float right = a.Right - 10f * sc;
            FText.DrawBorderString(sb, L.T("gift.title"), new Vector2(x, y), new Color(130, 235, 255), textScale * 1.35f);
            FText.DrawBorderString(sb, done ? L.T("hallu.done") : L.T("hallu.sub"), new Vector2(right, y + 10f * sc),
                done ? new Color(255, 220, 120) : new Color(180, 205, 230), textScale * 0.8f, 1f, 0f);
            y += FText.LineSpacing * textScale * 1.35f + 6f * sc;
            sb.Draw(pixel, new Rectangle((int)x, (int)y, (int)(right - x), Math.Max(1, (int)(2f * sc))), one, new Color(90, 220, 240) * 0.5f);
            y += 12f * sc;

            // 다섯 단계를 한 화면에 넣기 위해 조금 작게 (개수는 같은 줄에 표시)
            float lineH = FText.LineSpacing * textScale * 0.92f;
            float ts = textScale * 0.9f;
            Step(sb, ref y, x, lineH, ts, made || brain, L.F("gift.step.brain", GiftQuest.TissueCost), null);
            Step(sb, ref y, x, lineH, ts, made || souls >= GiftQuest.SoulCost, L.F("worship.step.collect", GiftQuest.SoulCost)
                + $"  ({(made ? GiftQuest.SoulCost : souls)}/{GiftQuest.SoulCost})", null);
            Step(sb, ref y, x, lineH, ts, made || wishes >= GiftQuest.WishCost, L.F("restore.step.collect", GiftQuest.WishCost)
                + $"  ({(made ? GiftQuest.WishCost : wishes)}/{GiftQuest.WishCost})", null);
            Step(sb, ref y, x, lineH, ts, made, L.T("gift.step.craft"), null);
            Step(sb, ref y, x, lineH, ts, done, L.T("gift.step.give"), null);

            string hint; Color hc;
            if (done) { hint = L.T("dlg.Gift_Halu.0"); hc = new Color(175, 238, 255); }
            else if (!BossTier.Installed) { hint = L.T("restore.noChecklist"); hc = new Color(255, 140, 120); }
            else { hint = L.F("gift.hint", RestoreQuest.DropAmount); hc = new Color(170, 190, 215); }
            FText.DrawBorderString(sb, hint, new Vector2(x, a.Bottom - 8f * sc), hc, textScale * 0.72f, 0f, 1f);
        }

        // ---- 우로보로스 퀘스트 [두 번째 계단] ----
        static void DrawOuro(SpriteBatch sb, Player player, float textScale)
        {
            bool done = OuroQuest.Done(player);
            bool made = done || player.HasItem(ModContent.ItemType<SecondStep>());
            bool met = OuroQuest.Met(player);
            int paths = Math.Min(player.CountItem(ModContent.ItemType<DeadEndPath>()), OuroQuest.PathCost);
            int light = Math.Min(player.CountItem(ItemID.SoulofLight), OuroQuest.SoulCost);
            int night = Math.Min(player.CountItem(ItemID.SoulofNight), OuroQuest.SoulCost);
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            Rectangle one = new Rectangle(0, 0, 1, 1);
            Rectangle a = FeedHudSystem.Scaled(Area);
            float sc = Scale;

            Rectangle pr = new Rectangle(a.X, a.Y, (int)(a.Width * PortraitWidthRatio), a.Height);
            sb.Draw(pixel, pr, one, new Color(10, 30, 45) * 0.55f);
            Asset<Texture2D> portrait = done ? smile : calm;
            if (portrait != null && portrait.IsLoaded)
            {
                Texture2D t = portrait.Value;
                float s = Math.Min((pr.Height - 8f * sc) / t.Height, (pr.Width - 8f * sc) / t.Width);
                sb.Draw(t, new Vector2(pr.Center.X, pr.Bottom - 4f * sc), null, Color.White, 0f, new Vector2(t.Width / 2f, t.Height), s, SpriteEffects.None, 0f);
            }

            float x = pr.Right + 24f * sc;
            float y = a.Y + 8f * sc;
            float right = a.Right - 10f * sc;
            FText.DrawBorderString(sb, L.T("ouro.title"), new Vector2(x, y), new Color(130, 235, 255), textScale * 1.35f);
            FText.DrawBorderString(sb, done ? L.T("hallu.done") : L.T("hallu.sub"), new Vector2(right, y + 10f * sc),
                done ? new Color(255, 220, 120) : new Color(180, 205, 230), textScale * 0.8f, 1f, 0f);
            y += FText.LineSpacing * textScale * 1.35f + 6f * sc;
            sb.Draw(pixel, new Rectangle((int)x, (int)y, (int)(right - x), Math.Max(1, (int)(2f * sc))), one, new Color(90, 220, 240) * 0.5f);
            y += 12f * sc;

            float lineH = FText.LineSpacing * textScale * 0.92f;
            float ts = textScale * 0.9f;
            Step(sb, ref y, x, lineH, ts, met, L.T("ouro.step.talk"), null);
            Step(sb, ref y, x, lineH, ts, made || OuroQuest.Beaten(player), L.T("ouro.step.beat"),
                met && !made ? L.F("ouro.recipe.call", OuroQuest.CallCost) : null);
            Step(sb, ref y, x, lineH, ts, made, L.T("ouro.step.craft"),
                made ? null : L.F("ouro.recipe.step", paths, OuroQuest.PathCost, light, night, OuroQuest.SoulCost));
            Step(sb, ref y, x, lineH, ts, done, L.T("gift.step.give"), null);

            string hint = done ? L.T("dlg.Ouro_Halu.0") : met ? L.T("ouro.hint") : L.T("ouro.hint.first");
            FText.DrawBorderString(sb, hint, new Vector2(x, a.Bottom - 8f * sc), done ? new Color(175, 238, 255) : new Color(170, 190, 215),
                textScale * 0.72f, 0f, 1f);
        }

        // ---- 아스모데이우스 퀘스트 [세 번째 계단] ----
        static void DrawThird(SpriteBatch sb, Player player, float textScale)
        {
            bool met = SeaQuest.Met(player, false), won = SeaQuest.Won(player, false);
            bool made = SeaQuest.ThirdMade(player);
            int tears = Math.Min(player.CountItem(ModContent.ItemType<DespairTear>()), SeaQuest.TearCost);
            Sheet(sb, textScale, asmo, met, "sea3.title", false, new[]
            {
                (met, L.T("sea3.step.talk"), null),
                (won, L.T("sea3.step.beat"), met && !won ? L.T("sea3.retry") : null),
                (made, L.T("sea3.step.craft"), won && !made ? L.F("sea3.recipe", tears, SeaQuest.TearCost) : null),
                (false, L.T("sea3.step.give"), made ? L.T("sea3.bring") : null),
            }, L.T(!met ? "sea3.hint.first" : !won ? "sea3.hint.beat" : "sea3.hint.give"));
        }

        // ---- 알트린데 퀘스트 [네 번째 계단] ----
        static void DrawFourth(SpriteBatch sb, Player player, float textScale)
        {
            bool met = SeaQuest.Met(player, true), won = SeaQuest.Won(player, true), done = SeaQuest.FourthDone(player);
            bool made = done || won && player.HasItem(ModContent.ItemType<FourthStep>());
            int teeth = Math.Min(player.CountItem(ModContent.ItemType<PassionTooth>()), SeaQuest.ToothCost);
            int iron = Math.Min(player.CountItem(ItemID.IronBar) + player.CountItem(ItemID.LeadBar), SeaQuest.IronCost);
            int luminite = Math.Min(player.CountItem(ItemID.LunarBar), SeaQuest.LuminiteCost);
            Sheet(sb, textScale, alt, met, "sea4.title", done, new[]
            {
                (met, L.T("sea4.step.talk"), null),
                (won, L.T("sea4.step.beat"), met && !won ? L.T("sea4.retry") : null),
                (made, L.T("sea4.step.craft"), won && !made ? L.F("sea4.recipe", teeth, SeaQuest.ToothCost, iron, SeaQuest.IronCost, luminite, SeaQuest.LuminiteCost) : null),
                (done, L.T("sea4.step.give"), made && !done ? L.T("sea4.bring") : null),
            }, done ? L.T("dlg.Sea_AltAfter.1") : L.T(!met ? "sea4.hint.first" : !won ? "sea4.hint.beat" : "sea4.hint.give"));
        }

        // 퀘스트 한 장: 왼쪽 초상화(만나기 전에는 그림자) + 제목 + 단계 + 아래 안내
        static void Sheet(SpriteBatch sb, float textScale, Asset<Texture2D> portrait, bool met, string title, bool done,
            (bool done, string text, string detail)[] steps, string hint)
        {
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            Rectangle one = new Rectangle(0, 0, 1, 1);
            Rectangle a = FeedHudSystem.Scaled(Area);
            float sc = Scale;

            Rectangle pr = new Rectangle(a.X, a.Y, (int)(a.Width * PortraitWidthRatio), a.Height);
            sb.Draw(pixel, pr, one, new Color(10, 30, 45) * 0.55f);
            if (portrait != null && portrait.IsLoaded)
            {
                Texture2D t = portrait.Value;
                float s = Math.Min((pr.Height - 8f * sc) / t.Height, (pr.Width - 8f * sc) / t.Width);
                sb.Draw(t, new Vector2(pr.Center.X, pr.Bottom - 4f * sc), null, met ? Color.White : new Color(8, 12, 24), 0f,
                    new Vector2(t.Width / 2f, t.Height), s, SpriteEffects.None, 0f);
            }

            float x = pr.Right + 24f * sc;
            float y = a.Y + 8f * sc;
            float right = a.Right - 10f * sc;
            FText.DrawBorderString(sb, L.T(title), new Vector2(x, y), new Color(130, 235, 255), textScale * 1.35f);
            FText.DrawBorderString(sb, done ? L.T("hallu.done") : L.T("hallu.sub"), new Vector2(right, y + 10f * sc),
                done ? new Color(255, 220, 120) : new Color(180, 205, 230), textScale * 0.8f, 1f, 0f);
            y += FText.LineSpacing * textScale * 1.35f + 6f * sc;
            sb.Draw(pixel, new Rectangle((int)x, (int)y, (int)(right - x), Math.Max(1, (int)(2f * sc))), one, new Color(90, 220, 240) * 0.5f);
            y += 12f * sc;

            float lineH = FText.LineSpacing * textScale * 0.92f;
            foreach (var step in steps)
                Step(sb, ref y, x, lineH, textScale * 0.9f, step.done, step.text, step.detail);

            FText.DrawBorderString(sb, hint, new Vector2(x, a.Bottom - 8f * sc), done ? new Color(175, 238, 255) : new Color(170, 190, 215),
                textScale * 0.72f, 0f, 1f);
        }

        static string Recipe(Player p, string key, int[] cost)
        {
            int fewest = Math.Min(Math.Min(p.CountItem(ItemID.FragmentSolar), p.CountItem(ItemID.FragmentVortex)),
                Math.Min(p.CountItem(ItemID.FragmentNebula), p.CountItem(ItemID.FragmentStardust)));
            return L.F(key, cost[0], cost[1]) + "   " + L.F("hallu.have", fewest, p.CountItem(ItemID.LunarBar));
        }

        static void Step(SpriteBatch sb, ref float y, float x, float lineH, float textScale, bool done, string text, string detail)
        {
            float sc = Scale;
            // 체크 칸 (글꼴에 없을 수 있는 기호 대신 직접 그림)
            Color box = done ? new Color(120, 255, 170) : new Color(150, 170, 190);
            Texture2D px = TextureAssets.MagicPixel.Value;
            Rectangle one = new Rectangle(0, 0, 1, 1);
            int size = (int)(lineH * 0.55f), t = Math.Max(1, (int)(2f * sc));
            int bx = (int)x, by = (int)(y + lineH * 0.18f);
            sb.Draw(px, new Rectangle(bx, by, size, t), one, box);
            sb.Draw(px, new Rectangle(bx, by + size - t, size, t), one, box);
            sb.Draw(px, new Rectangle(bx, by, t, size), one, box);
            sb.Draw(px, new Rectangle(bx + size - t, by, t, size), one, box);
            if (done)
                sb.Draw(px, new Rectangle(bx + 2 * t, by + 2 * t, size - 4 * t, size - 4 * t), one, box);
            FText.DrawBorderString(sb, text, new Vector2(x + 26f * sc, y), done ? new Color(200, 255, 215) : Color.White, textScale);
            y += lineH;
            if (detail != null)
            {
                FText.DrawBorderString(sb, detail, new Vector2(x + 26f * sc, y - 2f * sc), new Color(160, 185, 210), textScale * 0.7f);
                y += lineH * 0.72f;
            }
            y += 4f * sc;
        }
    }
}
