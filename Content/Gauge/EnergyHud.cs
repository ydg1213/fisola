using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;
using fisola.Content.Dialogue;
using fisola.Content.Skill;
using fisola.Items;

namespace fisola.Content.Gauge
{
    public class EnergyHud : ModSystem
    {
        // ===== 조정하기 쉬운 숫자들 =====
        const string PathFormat = "fisola/Content/Gauge/energy{0}";
        const float GaugeWidth = 320f;    // 화면에 그려지는 가로 길이
        const float LeftMargin = 24f;     // 화면 왼쪽 여백
        const float BottomMargin = 24f;   // 화면 아래 여백
        const bool ShowOnlyWhenUnlocked = true; // true면 돌진 해금 레벨(3) 이후에만 표시

        static Asset<Texture2D>[] textures;

        public override void Load()
        {
            if (Main.dedServ)
                return;

            textures = new Asset<Texture2D>[EnergyPlayer.MaxEnergy + 1];
            for (int i = 0; i < textures.Length; i++)
                textures[i] = ModContent.Request<Texture2D>(string.Format(PathFormat, i), AssetRequestMode.ImmediateLoad);
        }

        public override void Unload()
        {
            textures = null;
        }

        public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
        {
            int index = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
            if (index == -1)
                return;

            layers.Insert(index, new LegacyGameInterfaceLayer("fisola: Energy Gauge", delegate
            {
                DrawGauge(Main.spriteBatch);
                return true;
            }, InterfaceScaleType.None));
        }

        static void DrawGauge(SpriteBatch sb)
        {
            if (textures == null || Main.gameMenu)
                return;

            Player p = Main.LocalPlayer;

            // 대화창이 나오는 동안에는 숨김
            if (DialogueManager.Active)
                return;

            if (ShowOnlyWhenUnlocked && p.GetModPlayer<SerpentPlayer>().Level < DashPlayer.UnlockLevel)
                return;

            int energy = Math.Clamp(p.GetModPlayer<EnergyPlayer>().Energy, 0, EnergyPlayer.MaxEnergy);
            if (!textures[energy].IsLoaded)
                return;

            Texture2D tex = textures[energy].Value;
            float uiH = Main.screenHeight;

            float scale = GaugeWidth / tex.Width;
            float w = tex.Width * scale;
            float h = tex.Height * scale;
            Vector2 pos = new Vector2(LeftMargin, uiH - h - BottomMargin);

            sb.Draw(tex, pos, null, Color.White, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
        }
    }
}