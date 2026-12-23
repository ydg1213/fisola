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
    // ================================================================
    //  유전자 변이 시스템
    //   - 새 변이를 만들려면 Mutation을 상속한 클래스를 하나 만들고,
    //     아래 Mutations.All 배열에 한 줄만 추가하면 변이 화면에 자동으로 나타납니다.
    //   - 변이 그림은 '기본그림 경로 + 변이 Id' 이름 규칙입니다.
    //       예) Id가 "Predator"이면 SorrowPredator.png, HudCharCalmPredator.png
    //     변이 그림은 기본 그림과 같은 크기여야 하고, 파일이 없으면 기본 그림을 씁니다.
    //   - 전투 성능을 넣고 싶으면 Mutation의 가상 메서드(PostUpdateEquips 등)를 override 하세요.
    // ================================================================
    public abstract class Mutation
    {
        // 그림 이름에 붙는 한 단어. 기본형은 빈 문자열입니다.
        public abstract string Id { get; }
        public abstract string Name { get; }
        public virtual string Desc => "";

        // ----- 해금 -----
        public virtual string UnlockText => "";                 // 잠겨 있을 때 보이는 해금 조건 설명
        public virtual bool IsUnlocked(Player player) => true;
        public virtual string Progress(Player player) => "";    // 예: "12/30"

        // ----- 전투 성능 (지금은 모두 비어 있음, 나중에 override 해서 사용) -----
        public virtual void PostUpdateEquips(Player player) { }                                   // 이 변이가 적용된 동안 매 틱
        public virtual void ModifyWeaponDamage(Player player, Item item, ref StatModifier damage) { }
        public virtual void OnApply(Player player) { }                                            // 이 변이로 바뀔 때 한 번
        public virtual void OnRemove(Player player) { }                                           // 다른 변이로 바뀔 때 한 번
    }

    // 기본 상태 (원래 모습)
    public class BaseMutation : Mutation
    {
        public override string Id => "";
        public override string Name => L.T("mut.Base.name");
        public override string Desc => L.T("mut.Base.desc");
    }

    // 포식형: 먹이주기에서 음식을 총 30번 먹이면 해금
    public class PredatorMutation : Mutation
    {
        public const int RequiredFeeds = 30;

        public override string Id => "Predator";
        public override string Name => L.T("mut.Predator.name");
        public override string Desc => L.T("mut.Predator.desc");
        public override string UnlockText => L.F("mut.Predator.unlock", RequiredFeeds);

        public override bool IsUnlocked(Player player) =>
            player.GetModPlayer<FeedHudPlayer>().TotalFed >= RequiredFeeds;

        public override string Progress(Player player) =>
            $"{System.Math.Min(player.GetModPlayer<FeedHudPlayer>().TotalFed, RequiredFeeds)}/{RequiredFeeds}";
    }

    public static class Mutations
    {
        // 변이 화면에 나오는 순서입니다. 새 변이는 여기에 추가하세요.
        public static readonly Mutation[] All =
        {
            new BaseMutation(),
            new PredatorMutation(),
        };

        public static Mutation Find(string id)
        {
            if (string.IsNullOrEmpty(id))
                return All[0];
            foreach (Mutation m in All)
                if (m.Id == id)
                    return m;
            return All[0];
        }
    }

    // 캐릭터별로 저장되는 현재 변이
    public class MutationPlayer : ModPlayer
    {
        public string ActiveId = "";

        public Mutation Current => Mutations.Find(ActiveId);

        // 변이를 바꿉니다. 해금되지 않았으면 false
        public bool TrySelect(Mutation target)
        {
            if (target == null || target.Id == ActiveId)
                return false;
            if (!target.IsUnlocked(Player))
                return false;

            Current.OnRemove(Player);
            ActiveId = target.Id;
            target.OnApply(Player);
            return true;
        }

        public override void PostUpdateEquips() => Current.PostUpdateEquips(Player);

        public override void ModifyWeaponDamage(Item item, ref StatModifier damage) =>
            Current.ModifyWeaponDamage(Player, item, ref damage);

        public override void SaveData(TagCompound tag) => tag["mutation"] = ActiveId ?? "";

        public override void LoadData(TagCompound tag)
        {
            ActiveId = tag.GetString("mutation");
            // 삭제됐거나 잠긴 변이가 저장돼 있으면 기본형으로 (해금 판정은 접속 후 플레이어 정보가 준비된 뒤라 Id만 확인)
            if (!string.IsNullOrEmpty(ActiveId) && Mutations.Find(ActiveId).Id != ActiveId)
                ActiveId = "";
        }
    }

    // 현재 변이에 맞는 그림을 골라 주는 도우미
    public static class MutationArt
    {
        static readonly Dictionary<string, Asset<Texture2D>> cache = new Dictionary<string, Asset<Texture2D>>();

        public static void Clear() => cache.Clear();

        static Texture2D Load(string path)
        {
            if (!cache.TryGetValue(path, out Asset<Texture2D> asset))
            {
                asset = ModContent.HasAsset(path)
                    ? ModContent.Request<Texture2D>(path, AssetRequestMode.ImmediateLoad)
                    : null;
                cache[path] = asset;
            }
            return asset != null && asset.IsLoaded ? asset.Value : null;
        }

        // 현재 변이의 그림이 있으면 그것을, 없으면 fallback(기본 그림)을 돌려줍니다.
        public static Texture2D Pick(string basePath, Texture2D fallback) =>
            Pick(basePath, fallback, Main.LocalPlayer);

        public static Texture2D Pick(string basePath, Texture2D fallback, Player player)
        {
            if (player == null)
                return fallback;
            string id = player.GetModPlayer<MutationPlayer>().ActiveId;
            return PickFor(id, basePath, fallback);
        }

        // 지정한 변이 Id의 그림 (변이 화면에서 각 변이의 등신대를 보여줄 때 사용)
        public static Texture2D PickFor(string mutationId, string basePath, Texture2D fallback)
        {
            if (string.IsNullOrEmpty(mutationId))
                return fallback;
            return Load(basePath + mutationId) ?? fallback;
        }

        // 기본 그림 경로만 알 때 직접 불러오기 (변이 화면 등신대용)
        public static Texture2D LoadPlain(string path) => Load(path);
    }
}
