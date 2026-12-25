using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;
using fisola.Content.NPCs;
using fisola.Content.Hud;
using Terraria.GameInput;
using System.Text.RegularExpressions;
using fisola.Content.Locale;

namespace fisola.Content.Dialogue
{
    public class DialogueManager : ModSystem
    {
        // ===== 조정하기 쉬운 숫자들 =====
        const string BoxTexturePath = "fisola/Content/Dialogue/dialog";
        const float BoxWidthRatio = 0.6f;     // 대화창 가로 = 화면 너비 x 0.6
        const float BoxBottomMargin = 40f;    // 화면 아래 여백
        // 대화창 이미지 안에서 글자가 들어갈 영역 (이미지 크기에 대한 비율, 여백을 자른 이미지 기준)
        const float TextLeft = 0.34f;
        const float TextRight = 0.92f;
        const float TextTop = 0.38f;
	const float TextBottom = 0.84f;
	const float MinTextScale = 0.6f;
        const float TextScaleMul = 1.3f;        // 글자 크기 배율
        const float TypeSpeed = 1f;           // 한 프레임에 나오는 글자 수 (0 이하면 한 번에 표시)
        public const float TalkRange = 200f;  // 우클릭 가능 거리 (픽셀)
        const int ClickPaddingX = 40;         // 클릭 판정을 NPC 좌우로 넓히는 크기 (픽셀)
        const int ClickPaddingY = 40;         // 클릭 판정을 NPC 위아래로 넓히는 크기 (픽셀)
        const int AutoCheckInterval = 20;     // 자동 대화 조건 검사 간격 (프레임)
        const string PortraitPathFormat = "fisola/Content/Dialogue/Portraits/{0}";
        const float PortraitHeightRatio = 0.62f;   // 스프라이트 높이 = 화면 높이 x 0.62
        const float PortraitOverlapRatio = 0.10f;  // 스프라이트 아래쪽이 대화창 뒤에 가려지는 비율 (0이면 대화창 위에 딱 서 있음)
        const int PortraitFadeTicks = 8;           // 표정이 바뀔 때 나타나는 시간 (60 = 1초)
        const float PortraitRisePixels = 14f;      // 나타날 때 아래에서 올라오는 거리
        static readonly Color TextColor = new Color(30, 40, 110);

        // ===== 대화창 종류 (DialogueEntry.Box 값으로 고름) =====
        class BoxStyle
        {
            public string Path;
            public float Left, Right, Top, Bottom;   // 글자 영역 (이미지 크기에 대한 비율)
            public Color Text;
            public bool Glitch;                       // 글자가 가끔 어긋나는 효과
            public bool Plain;                        // 그림 없이 단순한 사각형으로 그림 (플레이어의 대사)
            public Asset<Texture2D> Tex;
        }

        static readonly Dictionary<string, BoxStyle> Boxes = new Dictionary<string, BoxStyle>
        {
            [""] = new BoxStyle { Path = BoxTexturePath, Left = TextLeft, Right = TextRight, Top = TextTop, Bottom = TextBottom, Text = TextColor },
            // 할루 전용: 어두운 홀로그램 창 (dialog_halu.png, 1096x277)
            [DialogueEntry.Halu] = new BoxStyle { Path = "fisola/Content/Dialogue/dialog_halu", Left = 0.31f, Right = 0.87f, Top = 0.33f, Bottom = 0.84f, Text = new Color(175, 238, 255), Glitch = true },
            // 아스모데이우스 / 알트린데 전용 (dialog_asmo.png, dialog_alt.png, 1096x324)
            [DialogueEntry.Asmo] = new BoxStyle { Path = "fisola/Content/Dialogue/dialog_asmo", Left = 0.36f, Right = 0.94f, Top = 0.32f, Bottom = 0.86f, Text = new Color(232, 218, 255) },
            [DialogueEntry.Alt] = new BoxStyle { Path = "fisola/Content/Dialogue/dialog_alt", Left = 0.36f, Right = 0.94f, Top = 0.32f, Bottom = 0.86f, Text = new Color(255, 226, 205) },
            // 플레이어의 대사: 단순한 창 + 내 캐릭터의 모습
            [DialogueEntry.Self] = new BoxStyle { Plain = true, Left = 0.06f, Right = 0.94f, Top = 0.30f, Bottom = 0.88f, Text = Color.White },
        };

        static readonly Vector2 PlainBoxSize = new Vector2(1096f, 230f);   // 단순한 대화창의 크기 (다른 창과 같은 가로)

        static BoxStyle CurrentBox => current != null && current.Box != null && Boxes.TryGetValue(current.Box, out BoxStyle s) ? s : Boxes[""];

        // ===== 상태 =====
        static DialogueEntry current;
        static string[] pages;
        static int pageIndex;
        static float charsShown;
        static int inputCooldown; // 대화 시작/종료 직후 입력 오작동 방지
	static bool prevMouseRight;
        static string[] portraits;      // 단락마다 쓸 표정 (null이면 없음)
        static string portraitName;     // 지금 보이는 표정
        static int portraitTimer;       // 표정이 바뀐 뒤 지난 시간
        static readonly Dictionary<string, Asset<Texture2D>> portraitCache = new Dictionary<string, Asset<Texture2D>>();
        static readonly Regex PortraitTag = new Regex(@"^\s*\[([A-Za-z0-9_]+)\]\s*", RegexOptions.Compiled);

        public static bool Active => current != null;
        public static bool InputBlocked => Active || inputCooldown > 0;

        public override void Load()
        {
            if (Main.dedServ)
                return;
            foreach (BoxStyle style in Boxes.Values)
                if (style.Path != null && ModContent.HasAsset(style.Path))
                    style.Tex = ModContent.Request<Texture2D>(style.Path, AssetRequestMode.ImmediateLoad);
        }

        public override void Unload()
        {
            foreach (BoxStyle style in Boxes.Values)
                style.Tex = null;
            current = null;
            pages = null;
            portraits = null;
            portraitName = null;
            portraitCache.Clear();
        }

        public override void OnWorldUnload()
        {
            current = null;
            portraitName = null;
        }

        // ===== 다른 코드에서 대화를 시작하는 방법 =====
        // DialogueManager.Start("Level6");  또는  DialogueManager.Start(entry);
        public static void Start(string id)
        {
            Start(DialogueDatabase.All.FirstOrDefault(e => e.Id == id));
        }

        public static void Start(DialogueEntry entry)
        {
            if (entry == null || Active || Main.dedServ)
                return;

            current = entry;
            string name = Main.LocalPlayer.name;
            pages = new string[entry.Pages.Length];
            portraits = new string[entry.Pages.Length];
            string lastPortrait = null;
            for (int i = 0; i < entry.Pages.Length; i++)
            {
                string text = entry.Pages[i];
                Match tag = PortraitTag.Match(text);
                if (tag.Success)
                {
                    string tagName = tag.Groups[1].Value;
                    lastPortrait = tagName.Equals("None", StringComparison.OrdinalIgnoreCase) ? null : tagName;
                    text = text.Substring(tag.Length);   // 태그는 화면에 보이지 않게 제거
                }
                // 번역 표에 dlg.(Id).(번호) 줄이 있으면 그 언어의 대사를 씀 (표정 태그는 위의 원문에서 읽음)
                string key = $"dlg.{entry.Id}.{i}";
                if (L.Has(key))
                    text = L.T(key);
                pages[i] = text.Replace("{player}", name);
                portraits[i] = lastPortrait;             // 태그가 없으면 앞 단락의 표정을 이어 씀
            }
            portraitName = null;
            SetPortrait(portraits[0]);
            pageIndex = 0;
            charsShown = TypeSpeed <= 0 ? 9999 : 0;
            inputCooldown = 10;
            Main.playerInventory = false;
        }

        static void Close()
        {
            current = null;
            pages = null;
            inputCooldown = 10;
            portraits = null;
            portraitName = null;
        }

        static void Advance()
        {
            // 글자가 나오는 중이면 먼저 전부 표시
            if (charsShown < pages[pageIndex].Length)
            {
                charsShown = pages[pageIndex].Length;
                return;
            }

            if (pageIndex < pages.Length - 1)
            {
                pageIndex++;
                SetPortrait(portraits[pageIndex]);
                charsShown = TypeSpeed <= 0 ? 9999 : 0;
                return;
            }

            // 선택지가 있는 대화는 버튼을 눌러야만 끝남
            if (HasChoices)
                return;

            // 마지막 단락 뒤의 입력: 대화 완료
            DialogueEntry done = current;
            Player player = Main.LocalPlayer;
            Close();
            player.GetModPlayer<DialoguePlayer>().MarkSeen(done.Id);
            done.OnComplete?.Invoke(player);
        }

        // ===== 선택지 =====
        static bool HasChoices => current != null && current.Choices != null && current.Choices.Length > 0;
        static bool ChoicesShown => HasChoices && pageIndex == pages.Length - 1 && charsShown >= pages[pageIndex].Length;
        static Rectangle[] choiceRects = new Rectangle[0];
        static int choiceHover = -1;

        static string ChoiceText(int i)
        {
            string key = $"dlg.{current.Id}.c{i}";
            return L.Has(key) ? L.T(key) : current.Choices[i];
        }

        static void Choose(int i)
        {
            DialogueEntry done = current;
            Player player = Main.LocalPlayer;
            SoundEngine.PlaySound(SoundID.MenuTick);
            Close();
            player.GetModPlayer<DialoguePlayer>().MarkSeen(done.Id);
            done.OnComplete?.Invoke(player);
            done.OnChoice?.Invoke(player, i);
        }

        // 마우스가 올라간 버튼은 그릴 때(DrawChoices) 그림과 같은 좌표로 정해 둠.
        // 여기서는 그 결과로 클릭·숫자 키를 처리.
        static void UpdateChoices()
        {
            if (choiceHover >= 0)
                Main.LocalPlayer.mouseInterface = true;

            int key = -1;
            Keys[] numbers = { Keys.D1, Keys.D2, Keys.D3, Keys.D4, Keys.D5, Keys.D6 };
            for (int i = 0; i < Math.Min(numbers.Length, current.Choices.Length); i++)
                if (Main.keyState.IsKeyDown(numbers[i]) && !Main.oldKeyState.IsKeyDown(numbers[i]))
                    key = i;

            bool click = PlayerInput.Triggers.JustPressed.MouseLeft || (Main.mouseLeft && Main.mouseLeftRelease);
            if (key >= 0)
                Choose(key);
            else if (choiceHover >= 0 && click)
                Choose(choiceHover);
        }

        // 대화창 오른쪽 위에 선택지 버튼을 쌓아서 그림
        static void DrawChoices(SpriteBatch sb, Vector2 boxPos, float w, BoxStyle style, float fontScale)
        {
            int n = current.Choices.Length;
            float bw = w * 0.36f;
            float bh = FText.LineSpacing * fontScale * 1.15f + 10f;
            float gap = 8f;
            float x = boxPos.X + w - bw - w * 0.03f;
            float y = boxPos.Y - n * (bh + gap) - 6f;
            if (choiceRects.Length != n)
                choiceRects = new Rectangle[n];

            Texture2D px = TextureAssets.MagicPixel.Value;
            Rectangle one = new Rectangle(0, 0, 1, 1);
            bool halu = current.Box == DialogueEntry.Halu;
            Color fill = halu ? new Color(8, 24, 38) : new Color(250, 245, 230);
            Color border = halu ? new Color(90, 225, 245) : new Color(60, 80, 160);

            // 그리는 중의 마우스 좌표는 그림과 같은 UI 좌표 → 여기서 판정해야 정확히 맞음
            Point mouse = Main.MouseScreen.ToPoint();
            choiceHover = -1;
            for (int i = 0; i < n; i++)
            {
                choiceRects[i] = new Rectangle((int)x, (int)(y + i * (bh + gap)), (int)bw, (int)bh);
                if (choiceRects[i].Contains(mouse))
                    choiceHover = i;
            }
            if (choiceHover >= 0)
                Main.LocalPlayer.mouseInterface = true;

            for (int i = 0; i < n; i++)
            {
                Rectangle r = choiceRects[i];
                bool hover = i == choiceHover;
                sb.Draw(px, r, one, fill * (hover ? 0.98f : 0.88f));
                int t = hover ? 3 : 2;
                Color b = hover ? Color.Lerp(border, Color.White, 0.4f) : border;
                sb.Draw(px, new Rectangle(r.X, r.Y, r.Width, t), one, b);
                sb.Draw(px, new Rectangle(r.X, r.Bottom - t, r.Width, t), one, b);
                sb.Draw(px, new Rectangle(r.X, r.Y, t, r.Height), one, b);
                sb.Draw(px, new Rectangle(r.Right - t, r.Y, t, r.Height), one, b);

                string label = (i + 1) + ". " + ChoiceText(i);
                bool atlas = FText.NeedsAtlas(label);
                float s = fontScale * 0.9f;
                float tw = FText.Measure(label, atlas).X * s;
                if (tw > r.Width - 20)
                    s *= (r.Width - 20) / tw;
                FText.DrawString(sb, label, new Vector2(r.X + 12, r.Y + (r.Height - FText.LineSpacing * s) / 2f), hover ? Color.White : style.Text, s, Vector2.Zero, atlas);
            }
        }

        static bool CanShow(DialogueEntry e, Player p, DialoguePlayer dp)
        {
            bool once = e.Once || e.Trigger == DialogueTrigger.Auto;
            if (once && dp.Seen(e.Id))
                return false;
            return e.Condition == null || e.Condition(p);
        }

        // ===== 매 프레임 처리 =====
        public override void UpdateUI(GameTime gameTime)
        {
            if (Main.gameMenu)
                return;

	    // 우클릭이 "이번 프레임에 새로 눌렸는지" 직접 계산
            bool rightClick = PlayerInput.Triggers.JustPressed.MouseRight;
            prevMouseRight = Main.mouseRight;

            if (inputCooldown > 0)
                inputCooldown--;

            Player p = Main.LocalPlayer;

            if (Active)
            {
                if (p.dead || !p.active)
                {
                    Close();
                    return;
                }

                Main.playerInventory = false;
                portraitTimer++;

                if (charsShown < pages[pageIndex].Length)
                    charsShown += TypeSpeed;

                if (inputCooldown == 0 && !Main.drawingPlayerChat && ChoicesShown)
                {
                    UpdateChoices();
                    return;
                }
                if (!ChoicesShown)
                    choiceHover = -1;

                if (inputCooldown == 0 && !Main.drawingPlayerChat)
                {
                    bool space = Main.keyState.IsKeyDown(Keys.Space) && !Main.oldKeyState.IsKeyDown(Keys.Space);
                    bool click = Main.mouseLeft && Main.mouseLeftRelease;
                    if (space || click)
                        Advance();
                }
                return;
            }

            if (inputCooldown > 0 || p.dead || !p.active || Main.playerInventory || Main.drawingPlayerChat)
                return;

            DialoguePlayer dp = p.GetModPlayer<DialoguePlayer>();

            // 1) NPC 우클릭 대화
            string speaker = rightClick && !p.GetModPlayer<FeedHudPlayer>().HudOpen ? HoveredSpeaker(p) : null;
            if (speaker != null)
            {
                TalkTo(p, speaker);
                return;
            }

            // 2) 특정 상황에서 자동으로 나오는 대화
            if (Main.GameUpdateCount % AutoCheckInterval == 0)
            {
                DialogueEntry auto = DialogueDatabase.All
                    .FirstOrDefault(e => e.Trigger == DialogueTrigger.Auto && CanShow(e, p, dp));
                Start(auto);
            }
        }

        // 말을 걸었을 때 나올 대화 (없으면 null)
        static DialogueEntry PickTalk(Player p, string speaker)
        {
            DialoguePlayer dp = p.GetModPlayer<DialoguePlayer>();
            return DialogueDatabase.All.FirstOrDefault(e => e.Trigger == DialogueTrigger.Talk && e.Speaker == speaker && CanShow(e, p, dp));
        }

        public static bool HasTalk(Player p, string speaker) => PickTalk(p, speaker) != null;

        // 할 말이 있으면 대화를 시작하고, 피솔라에게 할 말이 없으면 HUD를 엶
        static void TalkTo(Player p, string speaker)
        {
            DialogueEntry pick = PickTalk(p, speaker);
            if (pick != null)
                Start(pick);
            else if (speaker == DialogueEntry.Fisola)
                p.GetModPlayer<FeedHudPlayer>().SetHud(true);
        }

        // 마우스 아래에 있는 대화 가능한 NPC의 이름 (없으면 null). 이 플레이어에게 보이지 않는 NPC는 건너뜀
        static string HoveredSpeaker(Player p)
        {
            Point mouse = DialoguePlayer.MouseWorld.ToPoint();
            foreach (NPC npc in Main.ActiveNPCs)
            {
                if (npc.ModNPC is not ITalkNpc talker || !talker.VisibleTo(p))
                    continue;
                Rectangle hit = npc.Hitbox;
                hit.Inflate(12, 12);
                if (hit.Contains(mouse) && Vector2.Distance(p.Center, npc.Center) <= TalkRange)
                    return talker.Speaker;
            }
            return null;
        }

        // ===== 대화창 그리기 =====
        public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
        {
            int index = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
            if (index == -1)
                return;

            layers.Insert(index, new LegacyGameInterfaceLayer("fisola: Dialogue", delegate
            {
                DrawDialogue(Main.spriteBatch);
                return true;
            }, InterfaceScaleType.UI));
        }

        static void DrawDialogue(SpriteBatch sb)
        {
            BoxStyle style = CurrentBox;
            if (!Active || (!style.Plain && (style.Tex == null || !style.Tex.IsLoaded)))
                return;

            Vector2 size = style.Plain ? PlainBoxSize : style.Tex.Value.Size();
            float uiW = Main.screenWidth / Main.UIScale;
            float uiH = Main.screenHeight / Main.UIScale;

            float scale = Math.Min(uiW * BoxWidthRatio / size.X, 1f);
            float w = size.X * scale;
            float h = size.Y * scale;
            Vector2 pos = new Vector2((uiW - w) / 2f, uiH - h - BoxBottomMargin);

            if (style.Plain)
                PlayerTalk.DrawBox(sb, new Rectangle((int)pos.X, (int)pos.Y, (int)w, (int)h));
            else
            {
                DrawPortrait(sb, pos.X + w / 2f, pos.Y);
                sb.Draw(style.Tex.Value, pos, null, Color.White, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
            }

            // 게임 기본 글꼴에 없는 글자(일본어 등)가 있으면 이 단락 전체를 모드 글꼴로 그림
            bool atlas = FText.NeedsAtlas(pages[pageIndex]);
            float left = pos.X + w * style.Left;
            float top = pos.Y + h * style.Top;
            float maxWidth = w * (style.Right - style.Left);
            float maxHeight = h * (style.Bottom - style.Top);

            // 전체 문장을 기준으로 줄바꿈을 계산하고, 영역을 넘으면 글자를 줄여서 다시 계산
            float fontScale = Math.Clamp(w / 1100f, 0.7f, 1.4f) * TextScaleMul;
            List<string> lines = Wrap(pages[pageIndex], atlas, maxWidth, fontScale);
            while (fontScale > MinTextScale && lines.Count * FText.LineSpacing * fontScale > maxHeight)
            {
                fontScale -= 0.05f;
                lines = Wrap(pages[pageIndex], atlas, maxWidth, fontScale);
            }

            float lineHeight = FText.LineSpacing * fontScale;
            int remaining = (int)charsShown;

            // 할루 대화창: 가끔 한 줄이 옆으로 어긋나며 청록/분홍으로 갈라짐
            uint tick = Main.GameUpdateCount;
            bool glitchNow = style.Glitch && tick % 97 < 5;
            int glitchLine = (int)(tick / 97 % (uint)Math.Max(1, lines.Count));

            for (int i = 0; i < lines.Count && remaining > 0; i++)
            {
                string shown = lines[i].Length <= remaining ? lines[i] : lines[i].Substring(0, remaining);
                remaining -= lines[i].Length;
                Vector2 at = new Vector2(left, top + i * lineHeight);
                if (glitchNow && i == glitchLine)
                {
                    float off = 3f * fontScale;
                    FText.DrawString(sb, shown, at + new Vector2(-off, 0f), new Color(255, 80, 200) * 0.6f, fontScale, Vector2.Zero, atlas);
                    FText.DrawString(sb, shown, at + new Vector2(off, 0f), new Color(80, 240, 255) * 0.6f, fontScale, Vector2.Zero, atlas);
                    at.X += off * 0.5f;
                }
                FText.DrawString(sb, shown, at, style.Text, fontScale, Vector2.Zero, atlas);
            }

            if (ChoicesShown)
                DrawChoices(sb, pos, w, style, Math.Clamp(w / 1100f, 0.7f, 1.4f) * TextScaleMul);
        }

        static void SetPortrait(string name)
        {
            if (name == portraitName)
                return;

            portraitName = name;
            portraitTimer = 0;
            GetPortrait(name);   // 미리 불러오기 시작
        }

        static Asset<Texture2D> GetPortrait(string name)
        {
            if (name == null)
                return null;

            if (portraitCache.TryGetValue(name, out Asset<Texture2D> asset))
                return asset;

            string path = string.Format(PortraitPathFormat, name);
            if (ModContent.HasAsset(path))
                asset = ModContent.Request<Texture2D>(path, AssetRequestMode.AsyncLoad);
            else
                ModContent.GetInstance<FisolaMod>().Logger.Warn($"대화 표정 이미지를 찾을 수 없습니다: {path}");

            portraitCache[name] = asset;   // 없는 파일은 null로 기억해서 경고가 반복되지 않게 함
            return asset;
        }

        // 대화창 가운데를 축으로, 대화창 위에 표정 스프라이트를 그림
        static void DrawPortrait(SpriteBatch sb, float centerX, float boxTop)
        {
            if (portraitName == null)
                return;

            Asset<Texture2D> asset = GetPortrait(portraitName);
            if (asset == null || !asset.IsLoaded)
                return;

            // 유전자 변이 중이면 변이 그림(예: SorrowPredator.png)으로 교체
            string path = string.Format(PortraitPathFormat, portraitName);
            bool fisola = current == null || current.Box == null;   // 변이·옷은 피솔라에게만 (기본 대화창 = 피솔라의 대사)
            Texture2D t = fisola ? WardrobeLayers.Base(path, MutationArt.Pick(path, asset.Value)) : asset.Value;
            float uiH = Main.screenHeight / Main.UIScale;

            // 화면 위로 잘리지 않도록 높이를 제한
            float hatPad = fisola ? WardrobeLayers.HatPadTop() / (float)t.Height : 0f;   // 모자가 튀어나온 만큼 여유
            float height = Math.Min(uiH * PortraitHeightRatio, boxTop / (1f - PortraitOverlapRatio + hatPad));
            float scale = height / t.Height;
            float bottom = boxTop + height * PortraitOverlapRatio;

            float fade = MathHelper.Clamp(portraitTimer / (float)PortraitFadeTicks, 0f, 1f);
            float rise = (1f - fade) * PortraitRisePixels;

            Vector2 pos = new Vector2(centerX, bottom + rise);
            Vector2 origin = new Vector2(t.Width / 2f, t.Height);
            sb.Draw(t, pos, null, Color.White * fade, 0f, origin, scale, SpriteEffects.None, 0f);

            // 입은 옷 겹치기 (예: SorrowKnit.png, 포식형이면 SorrowPredatorKnit.png)
            if (fisola)
                WardrobeLayers.Draw(sb, path, pos, Color.White * fade, origin, scale);
        }

        // 글자 폭 기준 줄바꿈 (공백이 있으면 단어 단위, 없으면 글자 단위)
        static List<string> Wrap(string text, bool atlas, float maxWidth, float scale)
        {
            var lines = new List<string>();
            foreach (string para in text.Split('\n'))
            {
                string line = "";
                foreach (char c in para)
                {
                    string test = line + c;
                    if (line.Length > 0 && FText.Measure(test, atlas).X * scale > maxWidth)
                    {
                        int sp = line.LastIndexOf(' ');
                        if (sp > 0 && c != ' ')
                        {
                            lines.Add(line.Substring(0, sp));
                            line = line.Substring(sp + 1) + c;
                        }
                        else
                        {
                            lines.Add(line);
                            line = c == ' ' ? "" : c.ToString();
                        }
                    }
                    else
                    {
                        line = test;
                    }
                }
                lines.Add(line);
            }
            return lines;
        }
    }
}