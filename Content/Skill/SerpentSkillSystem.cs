using fisola.Content.Locale;
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;

namespace fisola.Content.Skill
{
    public class SerpentSkillSystem : ModSystem
    {
        // ===== 조정하기 쉬운 숫자들 =====
        const string DefaultKey = "R";   // 기본 스킬 키 (게임 설정에서 바꿀 수 있음)

        // 물방울 이펙트 (a, b, c 세 덩어리를 번갈아 배치)
        const string WavePathFormat = "fisola/Content/Skill/Wave/bubble_{0}";
        static readonly string[] WaveNames = { "a", "b", "c" };
        const float ClusterHeightRatio = 0.4f;  // 물방울 덩어리 한 줄의 높이 = 화면 높이 x 0.4
        const float ColumnSpacing = 0.9f;       // 덩어리 사이 간격 (1 = 딱 붙음, 작을수록 촘촘하고 겹침)
        const int RowCount = 2;                 // 줄 수 (2줄이면 엇갈려 배치되어 빽빽해짐)
        const float RowShiftRatio = 0.45f;      // 둘째 줄이 아래로 내려가는 정도 (덩어리 높이 기준)
        const float SwayPixels = 10f;           // 올라가면서 좌우로 흔들리는 폭

        // 푸른빛 필터
        static readonly Color FilterColor = new Color(60, 140, 255);
        const float FilterAlpha = 0.22f;       // 필터 진하기 (0 ~ 1)
        const int FilterFadeInTicks = 20;      // 서서히 나타나는 시간
        const int FilterFadeOutTicks = 60;     // 서서히 사라지는 시간

        public static ModKeybind SkillKey;
        static Asset<Texture2D>[] waveTex;

        public override void Load()
        {
            SkillKey = KeybindLoader.RegisterKeybind(Mod, "SerpentSkill", DefaultKey);

            if (Main.dedServ)
                return;

            // 세 이미지가 모두 있을 때만 사용, 하나라도 없으면 임시 효과로 대체
            var list = new List<Asset<Texture2D>>();
            foreach (string name in WaveNames)
            {
                string path = string.Format(WavePathFormat, name);
                if (!ModContent.HasAsset(path))
                {
                    list.Clear();
                    break;
                }
                list.Add(ModContent.Request<Texture2D>(path, AssetRequestMode.ImmediateLoad));
            }
            waveTex = list.Count == WaveNames.Length ? list.ToArray() : null;
        }

        public override void Unload()
        {
            SkillKey = null;
            waveTex = null;
        }

        // 키 이름 문자열 (대화 안내용)
        public static string KeyName()
        {
            if (SkillKey == null)
                return "?";
            var keys = SkillKey.GetAssignedKeys();
            return keys.Count > 0 ? string.Join("/", keys) : L.T("key.none");
        }

        public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
        {
            // 게임 화면에만 효과를 씌우고 체력바 같은 UI는 가리지 않도록 UI보다 먼저 그림
            int index = layers.FindIndex(l => l.Name == "Vanilla: Resource Bars");
            if (index == -1)
                index = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
            if (index == -1)
                return;

            layers.Insert(index, new LegacyGameInterfaceLayer("fisola: Skill Effects", delegate
            {
                DrawEffects(Main.spriteBatch);
                return true;
            }, InterfaceScaleType.UI));
        }

        static void DrawEffects(SpriteBatch sb)
        {
            if (Main.gameMenu)
                return;

            var skill = Main.LocalPlayer.GetModPlayer<SerpentSkillPlayer>();
            float uiW = Main.screenWidth;
            float uiH = Main.screenHeight;
            Texture2D pixel = TextureAssets.MagicPixel.Value;

            // 1) 화면 전체 푸른빛 필터
            if (skill.FilterTimer > 0)
            {
                int elapsed = SerpentSkillPlayer.FilterTicks - skill.FilterTimer;
                float fade = MathHelper.Clamp(elapsed / (float)FilterFadeInTicks, 0f, 1f)
                           * MathHelper.Clamp(skill.FilterTimer / (float)FilterFadeOutTicks, 0f, 1f);
                sb.Draw(pixel, new Rectangle(0, 0, (int)uiW + 1, (int)uiH + 1), FilterColor * (FilterAlpha * fade));
            }

            // 2) 물방울: 화면 맨 아래에서 시작해서 위로 올라가며 화면 밖으로 나감
            if (skill.Casting)
            {
                float progress = 1f - skill.CastTimer / (float)SerpentSkillPlayer.WaveTicks; // 0 -> 1

                if (waveTex != null)
                    DrawBubbles(sb, pixel, uiW, uiH, progress);
                else
                    DrawPlaceholder(sb, pixel, uiW, uiH, progress);
            }
        }

        // a, b, c 덩어리를 번갈아 가로로 깔고, 전체가 위로 올라감
        static void DrawBubbles(SpriteBatch sb, Texture2D pixel, float uiW, float uiH, float progress)
        {
            int maxW = 0, maxH = 0;
            foreach (var asset in waveTex)
            {
                if (!asset.IsLoaded)
                    return;
                maxW = Math.Max(maxW, asset.Value.Width);
                maxH = Math.Max(maxH, asset.Value.Height);
            }

            float clusterH = uiH * ClusterHeightRatio;
            float scale = clusterH / maxH;                 // 세 덩어리에 같은 배율을 써서 크기 차이 유지
            float cellW = maxW * scale * ColumnSpacing;    // 덩어리 하나가 차지하는 가로 칸 폭
            float rowShift = clusterH * RowShiftRatio;
            float bandH = clusterH + rowShift * (RowCount - 1);

            // 시작: 맨 아랫줄이 화면 맨 아래에 닿음 -> 끝: 맨 윗줄이 화면 위로 완전히 나감
            float top = MathHelper.Lerp(uiH - bandH, -bandH, progress);

            for (int row = 0; row < RowCount; row++)
            {
                float bottom = top + clusterH + row * rowShift;
                float xStart = -cellW + (row % 2 == 1 ? cellW / 2f : 0f); // 둘째 줄은 반 칸 엇갈리게

                int i = 0;
                for (float x = xStart; x < uiW + cellW; x += cellW, i++)
                {
                    Texture2D tex = waveTex[(i + row) % waveTex.Length].Value;
                    float sway = (float)Math.Sin(progress * 12f + i * 1.7f + row) * SwayPixels;
                    Vector2 pos = new Vector2(x + cellW / 2f + sway, bottom);
                    Vector2 origin = new Vector2(tex.Width / 2f, tex.Height); // 덩어리 아래 중앙 기준

                    sb.Draw(tex, pos, null, Color.White, 0f, origin, scale, SpriteEffects.None, 0f);
                }
            }
        }

        // 이미지가 없을 때 쓰는 임시 효과: 위로 갈수록 투명해지는 파란 띠
        static void DrawPlaceholder(SpriteBatch sb, Texture2D pixel, float uiW, float uiH, float progress)
        {
            float bandH = uiH * 0.35f;
            float top = MathHelper.Lerp(uiH - bandH, -bandH, progress);

            const int step = 4;
            for (float y = 0; y < bandH; y += step)
            {
                float a = y / bandH; // 위 0 -> 아래 1
                sb.Draw(pixel, new Rectangle(0, (int)(top + y), (int)uiW + 1, step),
                    new Color(140, 200, 255) * (0.55f * a));
            }
        }
    }
}