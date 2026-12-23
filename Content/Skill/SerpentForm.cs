using fisola.Content.Locale;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using fisola.Items;

namespace fisola.Content.Skill
{
    public enum SerpentFormKind { Sword = 0, Gun = 1, Staff = 2, Summon = 3 }

    // 세르펜트의 형태(근접/원거리/마법/소환)를 다루는 공용 도우미
    public static class SerpentForm
    {
        // 접두사 번호 (버전에 따라 이름이 달라서 번호로 지정)
        public const int PrefixLegendary = 81;  // 근접 최상위
        public const int PrefixUnreal = 82;     // 원거리 최상위
        public const int PrefixMythical = 83;   // 마법 최상위
        public const int PrefixGodly = 59;     // 소환 최상위

        // 프로비던스 패시브: 표식 없이 적중할 때마다 이 확률로 보너스 피해
        public const float ProvidenceChance = 0.5f;

        public static string[] Names => new[] { L.T("form.name.0"), L.T("form.name.1"), L.T("form.name.2"), L.T("form.name.3") };   // 번역 표의 form.name.번호
        public static readonly string[] PrefixNames = { "Legendary", "Unreal", "Mythical", "Godly" };

        public static int ItemTypeOf(SerpentFormKind kind)
        {
            switch (kind)
            {
                case SerpentFormKind.Gun: return ModContent.ItemType<serpent_gun>();
                case SerpentFormKind.Staff: return ModContent.ItemType<serpent_staff>();
                case SerpentFormKind.Summon: return ModContent.ItemType<serpent_summon>();
                default: return ModContent.ItemType<serpent>();
            }
        }

        public static int TopPrefixOf(SerpentFormKind kind)
        {
            switch (kind)
            {
                case SerpentFormKind.Gun: return PrefixUnreal;
                case SerpentFormKind.Staff: return PrefixMythical;
                case SerpentFormKind.Summon: return PrefixGodly;
                default: return PrefixLegendary;
            }
        }

        public static bool IsTopPrefix(int prefix) =>
            prefix == PrefixLegendary || prefix == PrefixUnreal || prefix == PrefixMythical || prefix == PrefixGodly;

        public static bool IsSerpentItem(Item item) => item != null && !item.IsAir && item.ModItem is serpent;

        // 무기의 형태 (세르펜트가 아니면 검으로 취급). 각 무기 클래스가 스스로 알려 줍니다.
        public static SerpentFormKind KindOf(Item item) =>
            item?.ModItem is serpent s ? s.Form : SerpentFormKind.Sword;

        // 이 아이템이 그 형태의 세르펜트인가
        public static bool Is(Item item, SerpentFormKind kind) => IsSerpentItem(item) && KindOf(item) == kind;

        // 들고 있는 세르펜트, 없으면 인벤토리에서 처음 찾은 것 (kind를 주면 그 형태만). 없으면 null
        public static Item Find(Player p, SerpentFormKind? kind = null)
        {
            if (IsSerpentItem(p.HeldItem) && (kind == null || KindOf(p.HeldItem) == kind))
                return p.HeldItem;
            for (int i = 0; i < p.inventory.Length; i++)
            {
                Item it = p.inventory[i];
                if (IsSerpentItem(it) && (kind == null || KindOf(it) == kind))
                    return it;
            }
            return null;
        }

        // 인벤토리(손에 든 아이템 포함)에 세르펜트 계열 아이템이 하나라도 있는가
        public static bool HasAny(Player p)
        {
            if (IsSerpentItem(Main.mouseItem) && p.whoAmI == Main.myPlayer)
                return true;
            for (int i = 0; i < p.inventory.Length; i++)
                if (IsSerpentItem(p.inventory[i]))
                    return true;
            return false;
        }

        // 현재 형태: 들고 있는 세르펜트, 없으면 인벤토리에서 처음 찾은 것
        public static SerpentFormKind Current(Player p)
        {
            if (IsSerpentItem(p.HeldItem))
                return KindOf(p.HeldItem);
            for (int i = 0; i < p.inventory.Length; i++)
                if (IsSerpentItem(p.inventory[i]))
                    return KindOf(p.inventory[i]);
            return SerpentFormKind.Sword;
        }

        // 형태 변환 해금 조건: Legendary / Unreal / Mythical / Godly 접두사가 붙은 세르펜트가 있는가
        public static bool CanChange(Player p)
        {
            if (IsSerpentItem(Main.mouseItem) && p.whoAmI == Main.myPlayer && IsTopPrefix(Main.mouseItem.prefix))
                return true;
            for (int i = 0; i < p.inventory.Length; i++)
            {
                Item it = p.inventory[i];
                if (IsSerpentItem(it) && IsTopPrefix(it.prefix))
                    return true;
            }
            return false;
        }

        // 인벤토리의 모든 세르펜트를 선택한 형태로 바꾸고 해당 형태의 최상위 접두사를 붙임
        public static bool TryChange(Player p, SerpentFormKind kind, out string message)
        {
            if (!HasAny(p))
            {
                message = L.T("form.noSerpent");
                return false;
            }
            if (!CanChange(p))
            {
                message = L.T("form.needPrefix");
                return false;
            }

            int changed = 0;
            for (int i = 0; i < p.inventory.Length; i++)
            {
                Item it = p.inventory[i];
                if (!IsSerpentItem(it) || KindOf(it) == kind)
                    continue;

                p.inventory[i] = MakeForm(kind, it.favorited);
                changed++;

                if (Main.netMode == NetmodeID.MultiplayerClient)
                    NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, p.whoAmI, i, p.inventory[i].prefix);
            }

            if (p.whoAmI == Main.myPlayer && IsSerpentItem(Main.mouseItem) && KindOf(Main.mouseItem) != kind)
            {
                Main.mouseItem = MakeForm(kind, false);
                changed++;
            }

            if (changed == 0)
            {
                message = L.T("form.msg.already");
                return false;
            }

            message = L.F("form.msg.changed", Names[(int)kind]);
            return true;
        }

        static Item MakeForm(SerpentFormKind kind, bool favorited)
        {
            Item n = new Item();
            n.SetDefaults(ItemTypeOf(kind));
            int prefix = TopPrefixOf(kind);
            n.Prefix(prefix);
            // 접두사 적용에 실패하면 이름만이라도 붙여서, 다음에 다시 형태를 바꿀 수 있게 함
            if (n.prefix != prefix)
                n.prefix = (byte)prefix;
            n.stack = 1;
            n.favorited = favorited;
            return n;
        }

        // 프로비던스 패시브(원거리/마법/소환 형태): 표식 없이 확률로 발동할지 판정
        public static bool ProvidenceProc(Player owner)
        {
            if (owner == null || !owner.active)
                return false;
            if (!owner.GetModPlayer<SerpentPlayer>().Has(SerpentProgress.ProvidenceKey))
                return false;
            return Main.rand.NextFloat() < ProvidenceChance;
        }

        // 피해 증가 적용 (검기 표식과 같은 증가율)
        public static void ApplyProvidence(Player owner, ref NPC.HitModifiers modifiers)
        {
            if (ProvidenceProc(owner))
                modifiers.FinalDamage *= 1f + QuenchMarkNPC.DamageBonus;
        }
    }
}
