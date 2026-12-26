using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent.Drawing;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.ObjectData;
using fisola.Content.Hallucination.Boss;
using fisola.Content.Locale;
using fisola.Content.Net;

namespace fisola.Content.Hallucination.Ouro
{
    // ================================================================
    //  정보석: 우로보로스를 처음 쓰러뜨리면 지하에 생기는 광석
    //   - 월드마다 한 번만 생깁니다. 이 기능이 없던 때 이미 쓰러뜨린 월드는 다음에 쓰러뜨릴 때 생깁니다.
    //   - 바닐라 하드모드 광석처럼 지하의 흙·돌을 바꿉니다. 집 벽이 있는 곳 근처는 피합니다.
    // ================================================================
    public class InfoStoneWorld : ModSystem
    {
        // ===== 조정하기 쉬운 숫자들 =====
        const int TilesPerVein = 40000;                  // 월드 넓이가 이만큼 늘 때마다 광맥 하나 (작을수록 많이 생김)
        const int VeinMin = 4, VeinMax = 8;              // 광맥 굵기·길이
        const int HouseRange = 15;                       // 집 벽에서 이만큼은 떨어뜨림 (칸)

        static bool spawned;

        public override void OnWorldLoad() => spawned = false;
        public override void OnWorldUnload() => spawned = false;
        public override void SaveWorldData(TagCompound tag) => tag["infoStone"] = spawned;
        public override void LoadWorldData(TagCompound tag) => spawned = tag.GetBool("infoStone");

        // 우로보로스가 쓰러졌을 때 (서버 / 싱글)
        public static void OpenPath()
        {
            if (spawned || Main.netMode == NetmodeID.MultiplayerClient)
                return;
            spawned = true;
            Generate();
            if (Main.netMode == NetmodeID.Server)
                FisolaNet.Packet(FisolaNet.PathOpened).Send();   // 각자 고른 언어로 표시
            else
                Announce();
        }

        // "길이 열렸습니다..." (받는 사람의 언어로)
        internal static void Announce() => FText.Chat(L.T("ouro.path"), new Color(130, 235, 255));

        static void Generate()
        {
            ushort type = (ushort)ModContent.TileType<InfoStoneTile>();
            int veins = (int)((long)Main.maxTilesX * Main.maxTilesY / TilesPerVein);
            int top = (int)Main.rockLayer, bottom = Main.UnderworldLayer - 20;
            if (bottom <= top)
                return;

            for (int tries = veins * 30; veins > 0 && tries > 0; tries--)
            {
                int x = WorldGen.genRand.Next(100, Main.maxTilesX - 100), y = WorldGen.genRand.Next(top, bottom);
                Tile t = Main.tile[x, y];
                if (!t.HasTile || !TileID.Sets.CanBeClearedDuringOreRunner[t.TileType] || NearHouse(x, y))
                    continue;
                WorldGen.OreRunner(x, y, WorldGen.genRand.Next(VeinMin, VeinMax), WorldGen.genRand.Next(VeinMin, VeinMax), type);
                veins--;
            }
        }

        static bool NearHouse(int x, int y)
        {
            for (int i = x - HouseRange; i <= x + HouseRange; i += 3)
                for (int j = y - HouseRange; j <= y + HouseRange; j += 3)
                    if (Main.wallHouse[Main.tile[i, j].WallType])
                        return true;
            return false;
        }
    }

    // ---- 정보석 블럭 ----
    public class InfoStoneTile : ModTile
    {
        public const int PickPower = 225;                // 루미나이트 등급 곡괭이

        static Asset<Texture2D> glow;

        public override void SetStaticDefaults()
        {
            TileID.Sets.Ore[Type] = true;
            Main.tileSolid[Type] = true;
            Main.tileBlockLight[Type] = true;
            Main.tileMergeDirt[Type] = true;
            Main.tileLighted[Type] = true;
            Main.tileSpelunker[Type] = true;
            Main.tileOreFinderPriority[Type] = 750;      // 금속 탐지기에서 엽록체보다 귀함
            Main.tileShine2[Type] = true;
            Main.tileShine[Type] = 900;
            MinPick = PickPower;
            MineResist = 4f;
            DustType = DustID.Electric;
            HitSound = SoundID.Tink;
            AddMapEntry(new Color(70, 190, 225), ModContent.GetInstance<InfoStone>().DisplayName, (name, i, j) =>
            {
                string mine = L.T("item.InfoStone");
                return FText.VanillaCanDraw(mine) ? mine : name;   // 게임 글꼴에 없는 글자면 영어 이름
            });
            if (!Main.dedServ)
                glow = ModContent.Request<Texture2D>(Texture + "_Glow");
        }

        public override void Unload() => glow = null;

        public override bool CanExplode(int i, int j) => false;

        public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
        {
            r = 0.04f; g = 0.16f; b = 0.20f;
        }

        // 결정만 어두운 곳에서도 은은하게 빛남
        public override void PostDraw(int i, int j, SpriteBatch spriteBatch)
        {
            Tile t = Main.tile[i, j];
            if (glow == null || !glow.IsLoaded || t.IsActuated || t.IsHalfBlock || t.Slope != SlopeType.Solid || !TileDrawing.IsVisible(t))
                return;
            float pulse = 0.55f + 0.25f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 2f + (i + j) * 0.35f);
            spriteBatch.Draw(glow.Value, HalluBlock.ScreenPos(i, j), new Rectangle(t.TileFrameX, t.TileFrameY, 16, 16), Color.White * pulse);
        }
    }

    // ---- 설치한 정보석 주괴 ----
    public class InfoBarTile : ModTile
    {
        public override void SetStaticDefaults()
        {
            Main.tileShine[Type] = 1100;
            Main.tileSolid[Type] = true;
            Main.tileSolidTop[Type] = true;
            Main.tileFrameImportant[Type] = true;
            DustType = DustID.Electric;
            TileObjectData.newTile.CopyFrom(TileObjectData.Style1x1);
            TileObjectData.newTile.StyleHorizontal = true;
            TileObjectData.newTile.LavaDeath = false;
            TileObjectData.addTile(Type);
            AddMapEntry(new Color(95, 130, 200));
        }
    }

    // [정보석]
    public class InfoStone : LocalizedItem
    {
        public override void SetStaticDefaults()
        {
            Item.ResearchUnlockCount = 100;
            ItemID.Sets.SortingPriorityMaterials[Type] = 100;
        }

        public override void SetDefaults()
        {
            Item.DefaultToPlaceableTile(ModContent.TileType<InfoStoneTile>());
            Item.width = 24;
            Item.height = 24;
            Item.rare = ItemRarityID.Purple;
            Item.value = Item.sellPrice(silver: 30);
        }

        protected override IEnumerable<(string, Color?)> Tip() { yield return (L.F("tip.InfoStone", InfoStoneTile.PickPower), new Color(150, 220, 240)); }
    }

    // [정보석 주괴]
    public class InfoBar : LocalizedItem
    {
        public const int StoneCost = 4;

        public override void SetStaticDefaults()
        {
            Item.ResearchUnlockCount = 25;
            ItemID.Sets.SortingPriorityMaterials[Type] = 101;
        }

        public override void SetDefaults()
        {
            Item.DefaultToPlaceableTile(ModContent.TileType<InfoBarTile>());
            Item.width = 30;
            Item.height = 20;
            Item.rare = ItemRarityID.Purple;
            Item.value = Item.sellPrice(gold: 1, silver: 20);
        }

        protected override IEnumerable<(string, Color?)> Tip() { yield return (L.T("tip.InfoBar"), new Color(150, 220, 240)); }

        public override void AddRecipes() =>
            CreateRecipe()
                .AddIngredient<InfoStone>(StoneCost)
                .AddTile(TileID.LunarCraftingStation)
                .Register();
    }
}
