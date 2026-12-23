using fisola.Content.Locale;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace fisola.Content.Hud
{
    // 입힐 수 있는 옷 한 벌(또는 모자) 정의. 새 옷을 추가하려면 아래 표에 한 줄만 넣으면 됩니다.
    //  - Id   : 겹침 그림 이름에 붙는 한 단어 (예: Knit -> SorrowKnit.png, HudCharCalmKnit.png)
    //  - Icon : 목록에 보이는 아이콘 (Content/Hud/ 폴더의 그림 이름)
    //  유전자 변이 중이면 (기본 그림 이름)+(변이 Id)+(옷 Id) 그림을 씁니다.
    //   예) 포식형 + 니트 -> SorrowPredatorKnit.png, HudCharCalmPredatorKnit.png
    //   그 변이용 그림이 없으면 옷을 그리지 않습니다 (몸 모양이 달라서 기본형 옷을 쓰면 어긋나기 때문).
    internal class WardrobeItem
    {
        public readonly string Id, Icon;
        readonly string name, desc;   // 번역 표에 ward.(Id).name / .desc 줄이 없을 때 쓰는 이름과 설명
        public string Name => L.Has("ward." + Id + ".name") ? L.T("ward." + Id + ".name") : name;
        public string Desc => L.Has("ward." + Id + ".desc") ? L.T("ward." + Id + ".desc") : desc;
        public readonly bool IsHat;
        public readonly int PadX, PadTop;   // 겹침 그림이 기본 그림보다 큰 만큼의 여백 (좌우 각각 / 위). 0이면 같은 크기

        public WardrobeItem(string id, string name, string desc, string icon, bool isHat, int padX = 0, int padTop = 0)
        {
            Id = id; this.name = name; this.desc = desc; Icon = icon; IsHat = isHat; PadX = padX; PadTop = padTop;
        }
    }

    internal static class WardrobeItems
    {
        // 챙이 기본 그림 밖으로 나가므로 모자 그림은 좌우 70, 위 60픽셀씩 더 큽니다.
        public static readonly WardrobeItem[] Hats =
        {
            new WardrobeItem("SunHat", "하얀 챙모자", "가느다란 리본이 달린 챙 넓은 하얀 모자", "SunHatIcon", true, 70, 60),
            new WardrobeItem("RedGlasses", "빨간테 안경", "똑똑해 보이는 둥근 빨간테 안경", "RedGlassesIcon", true),
        };

        public static readonly WardrobeItem[] Outfits =
        {
            new WardrobeItem("Knit", "니트", "매듭 장식이 달린 하늘색 골지 니트 홀터 탑", "KnitIcon", false),
            new WardrobeItem("Dress", "드레스", "주름이 흐르는 하늘색 시폰 롱 드레스", "DressIcon", false),
        };

        public static WardrobeItem Find(string id, bool hat)
        {
            if (string.IsNullOrEmpty(id))
                return null;
            foreach (WardrobeItem w in hat ? Hats : Outfits)
                if (w.Id == id)
                    return w;
            return null;
        }
    }

    // 캐릭터별로 저장되는 현재 복장 (모자 1개 + 한벌옷 1개)
    public class WardrobePlayer : ModPlayer
    {
        public string HatId = "";
        public string OutfitId = "";

        public override void SaveData(TagCompound tag)
        {
            tag["hat"] = HatId ?? "";
            tag["outfit"] = OutfitId ?? "";
        }

        public override void LoadData(TagCompound tag)
        {
            HatId = tag.GetString("hat");
            OutfitId = tag.GetString("outfit");
            // 삭제된 옷 이름이 남아 있으면 정리
            if (WardrobeItems.Find(HatId, true) == null) HatId = "";
            if (WardrobeItems.Find(OutfitId, false) == null) OutfitId = "";
        }

        internal string Worn(bool hat) => hat ? HatId : OutfitId;
        internal void Set(bool hat, string id)
        {
            if (hat) HatId = id ?? ""; else OutfitId = id ?? "";
        }
    }

    // 기본 그림 위에 옷/모자 겹침 그림을 덧그리는 도우미
    //  겹침 그림 이름 = (기본 그림 경로) + (옷 Id). 파일이 없으면 아무것도 그리지 않아서 오류가 나지 않습니다.
    //  겹침 그림은 기본 그림과 같은 크기이거나, WardrobeItem의 PadX·PadTop만큼 더 커야 합니다.
    internal static class WardrobeLayers
    {
        static readonly Dictionary<string, Asset<Texture2D>> cache = new Dictionary<string, Asset<Texture2D>>();

        public static void Clear() => cache.Clear();

        public static Asset<Texture2D> Get(string path)
        {
            if (cache.TryGetValue(path, out Asset<Texture2D> asset))
                return asset;

            asset = ModContent.HasAsset(path)
                ? ModContent.Request<Texture2D>(path, AssetRequestMode.AsyncLoad)
                : null;
            cache[path] = asset;
            return asset;
        }

        // basePath 예: "fisola/Content/Dialogue/Portraits/Sorrow". 옷 -> 모자 순서로 덧그립니다.
        public static void Draw(SpriteBatch sb, string basePath, Vector2 pos, Color color, Vector2 origin, float scale)
        {
            Player p = Main.LocalPlayer;
            if (p == null)
                return;
            WardrobePlayer wp = p.GetModPlayer<WardrobePlayer>();
            string mutation = p.GetModPlayer<MutationPlayer>().ActiveId ?? "";

            DrawOne(sb, basePath + mutation, WardrobeItems.Find(wp.OutfitId, false), pos, color, origin, scale);
            DrawOne(sb, basePath + mutation, WardrobeItems.Find(wp.HatId, true), pos, color, origin, scale);
        }

        // 모자를 쓰면 모자 위로 삐져나올 머리카락과 뿔을 지운 기본 그림(예: HappySunHatBase.png)으로 바꿉니다. 없으면 원래 그림 그대로.
        public static Texture2D Base(string basePath, Texture2D original)
        {
            Player p = Main.LocalPlayer;
            WardrobeItem hat = p == null ? null : WardrobeItems.Find(p.GetModPlayer<WardrobePlayer>().HatId, true);
            if (hat == null)
                return original;
            string mutation = p.GetModPlayer<MutationPlayer>().ActiveId ?? "";
            Asset<Texture2D> a = Get(basePath + mutation + hat.Id + "Base");
            return a != null && a.IsLoaded ? a.Value : original;
        }

        // 쓰고 있는 모자가 기본 그림 위로 튀어나오는 높이 (그림 픽셀). 화면 위로 잘리지 않게 할 때 씁니다.
        public static int HatPadTop() => WardrobeItems.Find(Main.LocalPlayer?.GetModPlayer<WardrobePlayer>().HatId, true)?.PadTop ?? 0;

        static void DrawOne(SpriteBatch sb, string basePath, WardrobeItem item, Vector2 pos, Color color, Vector2 origin, float scale)
        {
            if (item == null)
                return;
            Asset<Texture2D> a = Get(basePath + item.Id);
            if (a == null || !a.IsLoaded)
                return;
            sb.Draw(a.Value, pos, null, color, 0f, origin + new Vector2(item.PadX, item.PadTop), scale, SpriteEffects.None, 0f);
        }
    }
}
