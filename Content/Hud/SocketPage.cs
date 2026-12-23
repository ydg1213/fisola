using fisola.Content.Locale;
using System;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using fisola.Content.Skill;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace fisola.Content.Hud
{
    // HUD 두 번째 버튼의 '소켓' 화면. 좌표는 HudFrame.png(2048x768) 기준입니다.
    internal sealed class SocketPage : HudPage
    {
        // ---- HudPage (FeedHudSystem이 부름) ----
        public override int Slot => 1;
        public override string ButtonTip(Player player) => L.T("hud.btn.socket");
        public override void OnHudOpen() => Reset();
        public override void OnHudClose() => Reset();
        public override void OnEnter() => Reset();
        public override void OnLeave() => Reset();   // 다른 화면으로 가면 끌던 진주를 놓음
        public override void Update(Player player, HudInput input) =>
            Update(player.GetModPlayer<PearlPlayer>(), input.Mouse, input.Pressed, input.Released, input.RightPressed);
        public override void DrawButtonIcon(SpriteBatch sb, Player player, Rectangle button, bool hover) => DrawButtonIcon(sb, button, hover);
        public override void Draw(SpriteBatch sb, Player player, Point mouse, float textScale, ref string tip) =>
            Draw(sb, player.GetModPlayer<PearlPlayer>(), mouse, textScale, ref tip);

        // ===== 조정하기 쉬운 값들 =====
        const string TexPath = "fisola/Content/Hud/";
        static readonly Rectangle SwordBox = new Rectangle(323, 166, 278, 408);   // 칼이 들어가는 칸
        static readonly Rectangle PearlBox = new Rectangle(611, 169, 1161, 403);  // 진주들이 들어가는 칸
        const float SwordScaleMul = 1.1f;      // 칼 크기 배율 (1 = 칸에 딱 맞춤)
        const float GridPearlSize = 140f;      // 목록의 진주 이미지 크기
        static readonly float[] RowFrac = { 0.30f, 0.76f };  // 진주 줄의 세로 위치 (위쪽 줄, 아래쪽 줄)

        // 무기 이미지 안의 소켓 위치 (0~1)와 크기. 형태 순서: 검, 총, 지팡이, 삼지창
        static readonly string[] FormTexNames = { "SocketSword", "SocketGun", "SocketStaff", "SocketSummon" };
        static readonly Vector2[][] SocketFracs =
        {
            new[] { new Vector2(0.7497f, 0.2661f), new Vector2(0.4419f, 0.5959f) }, // [위쪽, 아래쪽]
            new[] { new Vector2(0.6854f, 0.3235f), new Vector2(0.4258f, 0.5784f) },
            new[] { new Vector2(0.6974f, 0.2652f), new Vector2(0.5873f, 0.4261f) },
            new[] { new Vector2(0.5305f, 0.4332f), new Vector2(0.4721f, 0.5576f) },
        };
        static readonly float[] RingFracs = { 0.125f, 0.1445f, 0.1415f, 0.137f };  // 소켓 테두리 지름 / 이미지 가로
        static int form;                       // 지금 그리는 형태 (SerpentFormKind 번호)
        const float OrbFrac = 0.70f;           // 진주 이미지에서 구슬 부분이 차지하는 비율

        static Asset<Texture2D>[] pearlTex;
        static Asset<Texture2D>[] swordTexs;
        static Asset<Texture2D> swordTex => swordTexs?[form];
        static int dragging = -1;              // 지금 끌고 있는 진주 번호 (-1 = 없음)

        public override void Load()
        {
            pearlTex = new Asset<Texture2D>[PearlTable.Count];
            for (int i = 0; i < pearlTex.Length; i++)
                pearlTex[i] = ModContent.Request<Texture2D>(TexPath + $"Pearl{i + 1:D2}", AssetRequestMode.ImmediateLoad);
            swordTexs = new Asset<Texture2D>[FormTexNames.Length];
            for (int i = 0; i < swordTexs.Length; i++)
                swordTexs[i] = ModContent.Request<Texture2D>(TexPath + FormTexNames[i], AssetRequestMode.ImmediateLoad);
        }

        public override void Unload()
        {
            pearlTex = null;
            swordTexs = null;
        }

        static void Reset() => dragging = -1;

        // ===== 좌표 =====
        static float Scale => FeedHudSystem.PanelScale;
        static float PearlImgSize => GridPearlSize * Scale;

        static Vector2 PearlCenter(int index)
        {
            int col = index % PearlTable.SlotsPerSocket;
            int row = index / PearlTable.SlotsPerSocket;
            Rectangle box = FeedHudSystem.Scaled(PearlBox);
            return new Vector2(box.X + box.Width * (0.1f + 0.2f * col), box.Y + box.Height * RowFrac[row]);
        }

        static bool PearlHit(int index, Point mouse) =>
            Vector2.Distance(mouse.ToVector2(), PearlCenter(index)) <= PearlImgSize * 0.38f;

        static Rectangle SwordRect()
        {
            Rectangle box = FeedHudSystem.Scaled(SwordBox);
            Texture2D tex = swordTex.Value;
            float s = Math.Min(box.Width / (float)tex.Width, box.Height / (float)tex.Height) * SwordScaleMul;
            float w = tex.Width * s;
            float h = tex.Height * s;
            return new Rectangle((int)(box.Center.X - w / 2f), (int)(box.Center.Y - h / 2f), (int)w, (int)h);
        }

        static Vector2 SocketCenter(int socket)
        {
            Rectangle r = SwordRect();
            return new Vector2(r.X + SocketFracs[form][socket].X * r.Width, r.Y + SocketFracs[form][socket].Y * r.Height);
        }

        static float SocketRing() => SwordRect().Width * RingFracs[form];

        static bool SocketHit(int socket, Point mouse) =>
            Vector2.Distance(mouse.ToVector2(), SocketCenter(socket)) <= SocketRing() * 1.1f;

        // ===== 입력 =====
        // pressed: 왼쪽 버튼을 누른 순간 / released: 뗀 순간 / rpressed: 오른쪽 버튼을 누른 순간
        static void Update(PearlPlayer pp, Point mouse, bool pressed, bool released, bool rpressed)
        {
            form = (int)SerpentForm.Current(pp.Player);
            // 우클릭: 장착된 진주 해제
            if (rpressed)
            {
                for (int s = 0; s < 2; s++)
                {
                    if (pp.Equipped(s) >= 0 && SocketHit(s, mouse))
                    {
                        pp.Unequip(s);
                        SoundEngine.PlaySound(SoundID.MenuClose);
                        break;
                    }
                }
            }

            // 해금된 진주를 눌러 끌기 시작
            if (pressed && dragging < 0)
            {
                for (int i = 0; i < PearlTable.Count; i++)
                {
                    if (pp.IsUnlocked(i) && PearlHit(i, mouse))
                    {
                        dragging = i;
                        SoundEngine.PlaySound(SoundID.MenuTick);
                        break;
                    }
                }
            }

            // 버튼을 떼면 소켓 위인지 확인해서 장착
            if (released && dragging >= 0)
            {
                int socket = PearlTable.SocketOf(dragging);
                if (SocketHit(socket, mouse) && pp.TryEquip(dragging))
                    SoundEngine.PlaySound(SoundID.MenuOpen);
                dragging = -1;
            }
        }

        // ===== 그리기 =====
        // 왼쪽 버튼 칸에 그리는 아이콘
        static void DrawButtonIcon(SpriteBatch sb, Rectangle button, bool hover)
        {
            if (pearlTex == null)
                return;
            DrawPearl(sb, 4, button.Center.ToVector2(), button.Height * 1.25f * (hover ? 1.1f : 1f), Color.White);
        }

        static void Draw(SpriteBatch sb, PearlPlayer pp, Point mouse, float textScale, ref string tip)
        {
            form = (int)SerpentForm.Current(pp.Player);
            if (swordTex == null)
                return;

            // 칼
            Rectangle sword = SwordRect();
            sb.Draw(swordTex.Value, sword, Color.White);

            // 안내 문구
            Rectangle pb = FeedHudSystem.Scaled(PearlBox);
            FText.DrawBorderString(sb, L.T("socket.help"),
                new Vector2(pb.Center.X, pb.Y + 16f * Scale), Color.White, textScale * 0.85f, 0.5f, 0f);

            // 소켓 (장착된 진주 / 끌고 있을 때 들어갈 자리 표시)
            float ring = SocketRing();
            for (int s = 0; s < 2; s++)
            {
                Vector2 center = SocketCenter(s);
                int equipped = pp.Equipped(s);
                bool hover = SocketHit(s, mouse);

                if (equipped >= 0)
                {
                    DrawPearl(sb, equipped, center, ring / OrbFrac, Color.White);
                    if (hover && dragging < 0)
                        tip = PearlTable.All[equipped].Name + "\n" + PearlTable.All[equipped].Description + "\n" + L.T("socket.rclick");
                }
                else if (dragging >= 0 && PearlTable.SocketOf(dragging) == s)
                {
                    float pulse = 0.35f + 0.2f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 6f);
                    DrawPearl(sb, dragging, center, ring / OrbFrac, Color.White * (hover ? 0.85f : pulse));
                }
                else if (hover && dragging < 0)
                {
                    tip = s == 0 ? L.T("socket.top") : L.T("socket.bottom");
                }
            }

            // 진주 목록
            for (int i = 0; i < PearlTable.Count; i++)
            {
                PearlInfo info = PearlTable.All[i];
                bool unlocked = pp.IsUnlocked(i);
                bool equippedNow = pp.Equipped(PearlTable.SocketOf(i)) == i;
                bool hover = dragging < 0 && PearlHit(i, mouse);
                Vector2 c = PearlCenter(i);

                Color color = !unlocked ? new Color(60, 60, 85)
                            : (dragging == i || equippedNow) ? Color.White * 0.45f
                            : Color.White;
                DrawPearl(sb, i, c, PearlImgSize * (hover ? 1.08f : 1f), color);

                Color nameColor = !unlocked ? new Color(120, 130, 160) : equippedNow ? Color.Gold : Color.White;
                string label = unlocked ? info.Name : L.F("socket.lockedName", info.Name);
                FText.DrawBorderString(sb, label, c + new Vector2(0f, PearlImgSize * 0.40f), nameColor, textScale * 0.8f, 0.5f, 0f);
                if (equippedNow)
                    FText.DrawBorderString(sb, L.T("socket.equipped"), c + new Vector2(0f, PearlImgSize * 0.40f + 20f * Scale), Color.Gold, textScale * 0.7f, 0.5f, 0f);

                if (hover)
                    tip = BuildTip(i, pp);
            }

            // 끌고 있는 진주는 마우스를 따라다님
            if (dragging >= 0)
                DrawPearl(sb, dragging, mouse.ToVector2(), PearlImgSize * 0.9f, Color.White * 0.9f);
        }

        static string BuildTip(int index, PearlPlayer pp)
        {
            PearlInfo info = PearlTable.All[index];
            var text = new StringBuilder();
            text.Append(info.Name).Append('\n').Append(info.Description);

            if (pp.IsUnlocked(index))
            {
                text.Append('\n').Append(PearlTable.SocketOf(index) == 0 ? L.T("socket.forTop") : L.T("socket.forBottom"));
            }
            else
            {
                text.Append('\n').Append(L.F("socket.unlock", info.UnlockText));
                if (info.Progress != null)
                    text.Append('\n').Append(L.F("socket.progress", info.Progress(pp)));
            }
            return text.ToString();
        }

        // imgSize: 진주 이미지(정사각형)를 그릴 한 변의 길이
        static void DrawPearl(SpriteBatch sb, int index, Vector2 center, float imgSize, Color color)
        {
            Texture2D tex = pearlTex[index].Value;
            sb.Draw(tex, center, null, color, 0f, tex.Size() / 2f, imgSize / tex.Width, SpriteEffects.None, 0f);
        }
    }
}
