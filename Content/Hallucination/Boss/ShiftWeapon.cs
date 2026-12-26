using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using fisola.Content.Locale;
using fisola.Content.Skill;

namespace fisola.Content.Hallucination.Boss
{
    // ================================================================
    //  보스가 떨어뜨리는 전용 무기의 공통 부분 (성장하지 않음)
    //   인벤토리에서 우클릭하면 근접 → 원거리 → 마법 → 소환 순서로 바뀝니다.
    // ================================================================
    public abstract class ShiftWeapon : LocalizedItem
    {
        protected abstract int NextForm { get; }
        protected abstract int TopPrefix { get; }        // 이 형태의 가장 좋은 접두사
        protected abstract void SetForm();
        protected abstract string FlavorKey { get; }     // 네 형태가 함께 쓰는 마지막 설명 줄
        protected abstract Color FlavorColor { get; }

        public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;

        public override void SetDefaults()
        {
            Item.width = 44;
            Item.height = 44;
            Item.noMelee = true;
            Item.autoReuse = true;
            Item.knockBack = 4f;
            Item.rare = ItemRarityID.Red;
            Item.value = Item.sellPrice(gold: 30);
            SetForm();
        }

        public override bool CanRightClick() => true;
        public override bool ConsumeItem(Player player) => false;

        public override void RightClick(Player player)
        {
            int prefix = Item.prefix;
            Item.ChangeItemType(NextForm);
            if (prefix > 0)   // 가장 좋은 접두사는 새 형태의 가장 좋은 접두사로, 그 밖은 쓸 수 있으면 그대로
                Item.Prefix(SerpentForm.IsTopPrefix(prefix) ? ((ShiftWeapon)Item.ModItem).TopPrefix : prefix);
            SoundEngine.PlaySound(SoundID.Item37 with { Pitch = 0.3f });
        }

        protected override IEnumerable<(string, Color?)> Tip()
        {
            yield return (L.T("tip." + Name), null);
            yield return (L.T("tip.shift"), new Color(130, 235, 255));
            yield return (L.T(FlavorKey), FlavorColor);
        }
    }
}
