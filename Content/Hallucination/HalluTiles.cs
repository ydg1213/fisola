using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace fisola.Content.Hallucination
{
    // ================================================================
    //  할루시네이션 블럭
    //   - 그림은 이어 붙이는 무늬 한 장입니다 (16의 배수 크기). 블럭 칸 위치에 따라 무늬의 다른 부분을 그려서
    //     여러 칸이 모이면 큰 무늬가 이어져 보입니다. (테라리아 블럭 시트 형식이 아님)
    //   - 비어 있는 쪽 가장자리는 어둡게 테두리를 그립니다.
    //   - (이름)_Glow.png 가 있으면 어두운 곳에서도 빛나는 부분으로 겹쳐 그립니다.
    //   - 골렘을 잡기 전에는 캐기·폭발·망치질·바꿔 놓기로 부서지지 않습니다.
    // ================================================================
    public abstract class HalluBlock : ModTile
    {
        const string Folder = "fisola/Content/Hallucination/Tiles/";
        protected abstract string ImageName { get; }
        protected abstract Color MapColor { get; }
        protected virtual Vector3 LightColor => Vector3.Zero;   // 블럭이 내는 빛 (0이면 없음)
        protected virtual int Dust => DustID.Stone;
        protected virtual float GlowStrength => 1f;

        public override string Texture => Folder + ImageName;

        Asset<Texture2D> glow;
        bool glowChecked;

        public override void SetStaticDefaults()
        {
            Main.tileSolid[Type] = true;
            Main.tileBlockLight[Type] = true;
            Main.tileMergeDirt[Type] = false;
            Main.tileLighted[Type] = LightColor != Vector3.Zero;
            MinPick = 200;
            MineResist = 2f;
            DustType = Dust;
            HitSound = SoundID.Tink;
            AddMapEntry(MapColor);
        }

        public override bool CanKillTile(int i, int j, ref bool blockDamaged) => HalluWorld.Breakable;
        public override bool CanExplode(int i, int j) => HalluWorld.Breakable;
        public override bool CanReplace(int i, int j, int tileTypeBeingPlaced) => HalluWorld.Breakable;
        public override bool Slope(int i, int j) => false;   // 비탈·반 블럭으로 만들지 않음

        public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
        {
            r = LightColor.X; g = LightColor.Y; b = LightColor.Z;
        }

        public override bool PreDraw(int i, int j, SpriteBatch spriteBatch)
        {
            Tile tile = Main.tile[i, j];
            Texture2D tex = TextureAssets.Tile[Type].Value;
            Rectangle src = PatternSource(tex, i, j);
            Vector2 pos = ScreenPos(i, j);
            Color light = Lighting.GetColor(i, j);
            if (tile.IsActuated)
                light *= 0.5f;

            spriteBatch.Draw(tex, pos, src, light);
            DrawEdges(spriteBatch, i, j, pos);

            Texture2D g = Glow();
            if (g != null && !tile.IsActuated)
            {
                float pulse = 0.75f + 0.25f * (float)System.Math.Sin(Main.GlobalTimeWrappedHourly * 2.2f + (i + j) * 0.15f);
                spriteBatch.Draw(g, pos, src, Color.White * pulse * GlowStrength);
            }
            return false;
        }

        Texture2D Glow()
        {
            if (!glowChecked)
            {
                glowChecked = true;
                string path = Texture + "_Glow";
                if (ModContent.HasAsset(path))
                    glow = ModContent.Request<Texture2D>(path);
            }
            return glow != null && glow.IsLoaded ? glow.Value : null;
        }

        public override void Unload()
        {
            glow = null;
        }

        // ---- 공용 그리기 도우미 ----
        internal static Rectangle PatternSource(Texture2D tex, int i, int j)
        {
            int cols = System.Math.Max(1, tex.Width / 16), rows = System.Math.Max(1, tex.Height / 16);
            return new Rectangle(i % cols * 16, j % rows * 16, 16, 16);
        }

        internal static Vector2 ScreenPos(int i, int j)
        {
            Vector2 zero = Main.drawToScreen ? Vector2.Zero : new Vector2(Main.offScreenRange);
            return new Vector2(i * 16, j * 16) - Main.screenPosition + zero;
        }

        static bool Open(int x, int y)
        {
            Tile t = Framing.GetTileSafely(x, y);
            return !t.HasTile || t.IsActuated || !Main.tileSolid[t.TileType] || Main.tileSolidTop[t.TileType];
        }

        static void DrawEdges(SpriteBatch sb, int i, int j, Vector2 pos)
        {
            Texture2D px = TextureAssets.MagicPixel.Value;
            Rectangle one = new Rectangle(0, 0, 1, 1);
            Color c = Color.Black * 0.55f;
            int x = (int)pos.X, y = (int)pos.Y;
            if (Open(i, j - 1)) sb.Draw(px, new Rectangle(x, y, 16, 2), one, c);
            if (Open(i, j + 1)) sb.Draw(px, new Rectangle(x, y + 14, 16, 2), one, c);
            if (Open(i - 1, j)) sb.Draw(px, new Rectangle(x, y, 2, 16), one, c);
            if (Open(i + 1, j)) sb.Draw(px, new Rectangle(x + 14, y, 2, 16), one, c);
        }
    }

    public class HalluShellTile : HalluBlock
    {
        protected override string ImageName => "HalluShell";
        protected override Color MapColor => new Color(53, 68, 86);
        protected override int Dust => DustID.Titanium;
    }

    public class ScleraCrystalTile : HalluBlock
    {
        protected override string ImageName => "ScleraCrystal";
        protected override Color MapColor => new Color(196, 200, 214);
        protected override Vector3 LightColor => new Vector3(0.10f, 0.10f, 0.12f);
        protected override int Dust => DustID.Glass;
    }

    public class IrisCircuitTile : HalluBlock
    {
        protected override string ImageName => "IrisCircuit";
        protected override Color MapColor => new Color(26, 120, 135);
        protected override Vector3 LightColor => new Vector3(0.04f, 0.22f, 0.26f);
        protected override int Dust => DustID.Electric;
    }

    public class PupilVoidTile : HalluBlock
    {
        protected override string ImageName => "PupilVoid";
        protected override Color MapColor => new Color(22, 20, 52);
        protected override Vector3 LightColor => new Vector3(0.08f, 0.06f, 0.16f);
        protected override int Dust => DustID.PurpleTorch;
    }

    public class DataBrickTile : HalluBlock
    {
        protected override string ImageName => "DataBrick";
        protected override Color MapColor => new Color(46, 55, 71);
        protected override int Dust => DustID.Titanium;
    }

    // ---- 눈물 발판 (플랫폼) ----
    public class TearPlatformTile : ModTile
    {
        public override string Texture => "fisola/Content/Hallucination/Tiles/TearPlatform";

        public override void SetStaticDefaults()
        {
            Main.tileLighted[Type] = true;
            Main.tileFrameImportant[Type] = true;
            Main.tileSolidTop[Type] = true;
            Main.tileSolid[Type] = true;
            Main.tileNoAttach[Type] = true;
            Main.tileTable[Type] = true;
            TileID.Sets.Platforms[Type] = true;
            TileID.Sets.DisableSmartCursor[Type] = true;
            AddToArray(ref TileID.Sets.RoomNeeds.CountsAsDoor);
            AddMapEntry(new Color(110, 180, 235));
            DustType = DustID.Glass;
            HitSound = SoundID.Shatter;
            MinPick = 200;
            AdjTiles = new int[] { TileID.Platforms };

            TileObjectData.newTile.CoordinateHeights = new[] { 16 };
            TileObjectData.newTile.CoordinateWidth = 16;
            TileObjectData.newTile.CoordinatePadding = 2;
            TileObjectData.newTile.StyleHorizontal = true;
            TileObjectData.newTile.StyleMultiplier = 27;
            TileObjectData.newTile.StyleWrapLimit = 27;
            TileObjectData.newTile.UsesCustomCanPlace = false;
            TileObjectData.newTile.LavaDeath = false;
            TileObjectData.addTile(Type);
        }

        public override bool CanKillTile(int i, int j, ref bool blockDamaged) => HalluWorld.Breakable;
        public override bool CanExplode(int i, int j) => HalluWorld.Breakable;
        public override bool CanReplace(int i, int j, int tileTypeBeingPlaced) => HalluWorld.Breakable;
        public override bool Slope(int i, int j) => false;

        public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
        {
            r = 0.05f; g = 0.12f; b = 0.2f;
        }

        public override bool PreDraw(int i, int j, SpriteBatch spriteBatch)
        {
            Texture2D tex = TextureAssets.Tile[Type].Value;
            Rectangle src = new Rectangle(i % System.Math.Max(1, tex.Width / 16) * 16, 0, 16, System.Math.Min(16, tex.Height));
            spriteBatch.Draw(tex, HalluBlock.ScreenPos(i, j), src, Lighting.GetColor(i, j));
            return false;
        }
    }

    // ================================================================
    //  벽 (블럭과 같은 방식으로 무늬를 이어 그림)
    // ================================================================
    public abstract class HalluWall : ModWall
    {
        protected abstract string ImageName { get; }
        protected abstract Color MapColor { get; }
        protected virtual Vector3 LightColor => Vector3.Zero;

        public override string Texture => "fisola/Content/Hallucination/Walls/" + ImageName;

        Asset<Texture2D> glow;
        bool glowChecked;

        public override void SetStaticDefaults()
        {
            Main.wallHouse[Type] = false;
            Main.wallLight[Type] = false;
            DustType = DustID.Titanium;
            AddMapEntry(MapColor);
        }

        // 골렘 전에는 망치로 부서지지 않음
        public override void KillWall(int i, int j, ref bool fail)
        {
            if (!HalluWorld.Breakable)
                fail = true;
        }

        public override bool CanExplode(int i, int j) => HalluWorld.Breakable;

        public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
        {
            r = LightColor.X; g = LightColor.Y; b = LightColor.Z;
        }

        public override bool PreDraw(int i, int j, SpriteBatch spriteBatch)
        {
            Texture2D tex = TextureAssets.Wall[Type].Value;
            Rectangle src = HalluBlock.PatternSource(tex, i, j);
            Vector2 pos = HalluBlock.ScreenPos(i, j);
            spriteBatch.Draw(tex, pos, src, Lighting.GetColor(i, j));

            if (!glowChecked)
            {
                glowChecked = true;
                if (ModContent.HasAsset(Texture + "_Glow"))
                    glow = ModContent.Request<Texture2D>(Texture + "_Glow");
            }
            if (glow != null && glow.IsLoaded)
            {
                float pulse = 0.45f + 0.2f * (float)System.Math.Sin(Main.GlobalTimeWrappedHourly * 1.6f + i * 0.2f);
                spriteBatch.Draw(glow.Value, pos, src, Color.White * pulse);
            }
            return false;
        }

        public override void Unload() { glow = null; }
    }

    public class ScleraWallTile : HalluWall
    {
        protected override string ImageName => "ScleraWall";
        protected override Color MapColor => new Color(80, 90, 106);
    }

    public class CircuitWallTile : HalluWall
    {
        protected override string ImageName => "CircuitWall";
        protected override Color MapColor => new Color(14, 48, 58);
        protected override Vector3 LightColor => new Vector3(0.01f, 0.06f, 0.07f);
    }

    // ================================================================
    //  설치용 아이템 (골렘 이후 캐면 나옴)
    // ================================================================
    public abstract class HalluPlaceItem : ModItem
    {
        protected abstract string ImageName { get; }
        public override string Texture => "fisola/Content/Hallucination/Items/" + ImageName + "Item";

        public override void SetStaticDefaults()
        {
            Item.ResearchUnlockCount = 100;
        }
    }

    public class HalluShellItem : HalluPlaceItem
    {
        protected override string ImageName => "HalluShell";
        public override void SetDefaults() { Item.DefaultToPlaceableTile(ModContent.TileType<HalluShellTile>()); Item.rare = ItemRarityID.Yellow; }
    }

    public class ScleraCrystalItem : HalluPlaceItem
    {
        protected override string ImageName => "ScleraCrystal";
        public override void SetDefaults() { Item.DefaultToPlaceableTile(ModContent.TileType<ScleraCrystalTile>()); Item.rare = ItemRarityID.Yellow; }
    }

    public class IrisCircuitItem : HalluPlaceItem
    {
        protected override string ImageName => "IrisCircuit";
        public override void SetDefaults() { Item.DefaultToPlaceableTile(ModContent.TileType<IrisCircuitTile>()); Item.rare = ItemRarityID.Yellow; }
    }

    public class PupilVoidItem : HalluPlaceItem
    {
        protected override string ImageName => "PupilVoid";
        public override void SetDefaults() { Item.DefaultToPlaceableTile(ModContent.TileType<PupilVoidTile>()); Item.rare = ItemRarityID.Yellow; }
    }

    public class DataBrickItem : HalluPlaceItem
    {
        protected override string ImageName => "DataBrick";
        public override void SetDefaults() { Item.DefaultToPlaceableTile(ModContent.TileType<DataBrickTile>()); Item.rare = ItemRarityID.Yellow; }
    }

    public class TearPlatformItem : HalluPlaceItem
    {
        protected override string ImageName => "TearPlatform";
        public override void SetStaticDefaults() { Item.ResearchUnlockCount = 200; }
        public override void SetDefaults() { Item.DefaultToPlaceableTile(ModContent.TileType<TearPlatformTile>()); Item.rare = ItemRarityID.Yellow; }
    }

    public class ScleraWallItem : HalluPlaceItem
    {
        protected override string ImageName => "ScleraWall";
        public override void SetStaticDefaults() { Item.ResearchUnlockCount = 400; }
        public override void SetDefaults() { Item.DefaultToPlaceableWall(ModContent.WallType<ScleraWallTile>()); Item.rare = ItemRarityID.Yellow; }
    }

    public class CircuitWallItem : HalluPlaceItem
    {
        protected override string ImageName => "CircuitWall";
        public override void SetStaticDefaults() { Item.ResearchUnlockCount = 400; }
        public override void SetDefaults() { Item.DefaultToPlaceableWall(ModContent.WallType<CircuitWallTile>()); Item.rare = ItemRarityID.Yellow; }
    }
}
