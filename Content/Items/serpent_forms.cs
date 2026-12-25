using fisola.Content.Locale;
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using fisola.Content.Projectiles;
using fisola.Content.Skill;

namespace fisola.Items
{
    // 총 / 지팡이 형태의 공통 부분.
    // serpent를 상속하므로 레벨별 공격력, 스킬(돌진 등), 먹이주기, 진주 효과가 그대로 이어집니다.
    public abstract class SerpentShooterForm : serpent
    {
        protected abstract int SmallShotType { get; }
        protected abstract int BigShotType { get; }
        protected abstract int CountMult { get; }       // 검기 개수 배율
        protected abstract float DamageMult { get; }    // 검기 피해 배율
        protected abstract string FormLine { get; }     // 툴팁: 형태 설명
        protected abstract string ShotName { get; }     // 툴팁: 투사체 이름 (탄 / 마법 구체)

        int comboStep;
        uint lastShootTick;

        public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
        {
            if (player.altFunctionUse == 2)
                return ShootAlt(player, source, velocity, damage, knockback);

            if (Main.GameUpdateCount - lastShootTick > ComboResetTicks)
                comboStep = 0;
            lastShootTick = Main.GameUpdateCount;

            int level = player.GetModPlayer<SerpentPlayer>().Level;
            int extra = level >= 9 ? Level9ExtraSlashes : 0;
            float range = BaseRangeMultiplier * (level >= 6 ? SerpentProgress.RangeMultiplier : 1f);

            int small = SmallShotType;
            int big = BigShotType;
            int m = CountMult;

            Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);
            Vector2 spawn = player.MountedCenter + dir * 24f;

            int smallDamage = (int)(damage * SmallDamageRatio * DamageMult);
            int bigDamage = (int)(damage * BigDamageRatio * DamageMult);

            switch (comboStep)
            {
                case 0:
                    Fan(source, spawn, dir, small, (3 + extra) * m, FanStepDegrees / m, 11f, smallDamage, knockback, range);
                    break;
                case 1:
                    Fan(source, spawn, dir, small, (5 + extra) * m, FanStepDegrees / m, 11f, smallDamage, knockback, range);
                    break;
                default:
                    Fan(source, spawn, dir, big, (1 + extra) * m, BigFanStepDegrees / m, 9f, bigDamage, knockback * 1.5f, range);
                    Fan(source, spawn, dir, small, 4 * m, 30f / m, 11f, smallDamage, knockback, range);
                    break;
            }

            comboStep = (comboStep + 1) % 3;
            return false;
        }

        static void Fan(IEntitySource source, Vector2 pos, Vector2 dir, int type, int count, float stepDegrees, float speed, int dmg, float kb, float rangeMult)
        {
            for (int i = 0; i < count; i++)
            {
                float offset = MathHelper.ToRadians((i - (count - 1) / 2f) * stepDegrees);
                Vector2 vel = dir.RotatedBy(offset) * speed * rangeMult;
                Projectile.NewProjectile(source, pos, vel, type, dmg, kb, Main.myPlayer);
            }
        }

        public override void ModifyTooltips(List<TooltipLine> tooltips)
        {
            base.ModifyTooltips(tooltips);

            foreach (TooltipLine line in tooltips)
            {
                if (line.Name == "SerpentPassive")
                    line.Text = L.F("tip.passive.shooter", (int)(SerpentForm.ProvidenceChance * 100), ShotName, (int)(QuenchMarkNPC.DamageBonus * 100));
            }
            tooltips.Add(new TooltipLine(Mod, "SerpentForm", FormLine));
        }

        public override void AddRecipes() { } // 형태 변환으로만 얻음
    }

    // ===== 원거리: 총 =====
    public class serpent_gun : SerpentShooterForm
    {
        public override SerpentFormKind Form => SerpentFormKind.Gun;
        public override string Texture => "fisola/Content/Items/serpent_gun";

        protected override int SmallShotType => ModContent.ProjectileType<gun_bullet_small>();
        protected override int BigShotType => ModContent.ProjectileType<gun_bullet_big>();
        protected override int CountMult => 1;
        protected override float DamageMult => 1f;
        protected override string ShotName => L.T("shot.bullet");
        protected override string FormLine => L.T("form.line.gun");

        public override void SetDefaults()
        {
            base.SetDefaults();
            Item.DamageType = DamageClass.Ranged;
            Item.noMelee = true;
            Item.useStyle = ItemUseStyleID.Shoot;
            Item.useAmmo = AmmoID.None;     // 탄약 소모 없음
            Item.width = 56;
            Item.height = 56;
            Item.UseSound = SoundID.Item11;
            Item.shoot = ModContent.ProjectileType<gun_bullet_small>();
            Item.shootSpeed = 11f;
        }

        public override Vector2? HoldoutOffset() => new Vector2(-4f, 0f);

        // ===== 우클릭: 차징 -> 다음 좌클릭을 누르는 동안 큰 탄 연사 =====
        protected override int AltHoldType => ModContent.ProjectileType<SerpentGunCharge>();
        static int BarrageType => ModContent.ProjectileType<SerpentGunBarrage>();
        protected override string AltTooltip =>
            L.F("tip.alt.gun", 60 / SerpentAlt.BarrageInterval, SerpentAlt.BarrageTicks / 60f, (int)Math.Round(SerpentAlt.BarrageRatio(Main.LocalPlayer.GetModPlayer<SerpentPlayer>().Level) * 100));

        protected override bool CanStartAlt(Player player) =>
            base.CanStartAlt(player) && !player.GetModPlayer<SerpentAltPlayer>().GunLoaded
            && player.ownedProjectileCounts[BarrageType] < 1;

        public override bool CanUseItem(Player player)
        {
            // 장전된 상태의 좌클릭은 연사로 바뀜
            if (player.altFunctionUse != 2 && player.GetModPlayer<SerpentAltPlayer>().GunLoaded)
            {
                ApplyUseMode(true);
                Item.shoot = BarrageType;
                return player.ownedProjectileCounts[BarrageType] < 1;
            }
            return base.CanUseItem(player);
        }

        public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
        {
            if (player.altFunctionUse != 2 && type == BarrageType)
            {
                player.GetModPlayer<SerpentAltPlayer>().GunLoaded = false;
                Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);
                Projectile.NewProjectile(source, player.MountedCenter, dir, BarrageType, damage, knockback, player.whoAmI);
                return false;
            }
            return base.Shoot(player, source, position, velocity, type, damage, knockback);
        }
    }

    // ===== 마법: 지팡이 =====
    public class serpent_staff : SerpentShooterForm
    {
        public override SerpentFormKind Form => SerpentFormKind.Staff;
        public override string Texture => "fisola/Content/Items/serpent_staff";

        // 마나 소모 (라스트 프리즘과 같은 10)
        const int ManaCost = 10;

        protected override int SmallShotType => ModContent.ProjectileType<magic_orb_small>();
        protected override int BigShotType => ModContent.ProjectileType<magic_orb_big>();
        protected override int CountMult => 2;
        protected override float DamageMult => 0.5f;
        protected override string ShotName => L.T("shot.orb");
        protected override string FormLine => L.F("form.line.staff", ManaCost);

        public override void SetStaticDefaults()
        {
            Item.staff[Type] = true; // 지팡이를 들어 올리는 자세
        }

        public override void SetDefaults()
        {
            base.SetDefaults();
            Item.DamageType = DamageClass.Magic;
            Item.noMelee = true;
            Item.useStyle = ItemUseStyleID.Shoot;
            Item.mana = ManaCost;
            Item.width = 56;
            Item.height = 56;
            Item.UseSound = SoundID.Item8;
            Item.shoot = ModContent.ProjectileType<magic_orb_small>();
            Item.shootSpeed = 11f;
        }

        // ===== 우클릭: 짧은 캐스팅 후 누르는 동안 레이저 =====
        protected override int AltHoldType => ModContent.ProjectileType<SerpentLaser>();
        protected override string AltTooltip =>
            L.F("tip.alt.staff", SerpentAlt.LaserCastTicks / 60f, (int)(SerpentAlt.LaserDamageRatio * 100), 60 / SerpentAlt.LaserHitCooldown, SerpentAlt.LaserManaCost * 60 / SerpentAlt.LaserManaInterval);
    }

    // ===== 소환: 삼지창 =====
    public class serpent_summon : serpent
    {
        public override SerpentFormKind Form => SerpentFormKind.Summon;
        public override string Texture => "fisola/Content/Items/serpent_summon";

        // ===== 소환수 피해 =====
        // 몇 마리든 채찍과 함께 쓰면 검과 비슷한 초당 피해가 되도록, 수가 늘면 한 마리의 피해가 줄어듦
        //  전체 피해는 마릿수의 MinionGrowth 제곱에 비례 (1 = 마릿수만큼 늘어남, 0 = 늘지 않음)
        const float MinionBase = 1.5f;       // 한 마리뿐일 때: 무기 공격력의 150%
        const float MinionGrowth = 0.4f;
        // 한 마리가 전체에서 차지하는 몫 (1마리 = 1, 10마리 = 0.25)
        public static float MinionShare(int count) => (float)Math.Pow(Math.Max(1, count), MinionGrowth - 1f);
        // 한 마리의 피해 (무기 공격력에 대한 비율)
        public static float MinionRatio(Player player, int count) =>
            MinionBase * MinionShare(count) * SerpentAlt.Growth(player.GetModPlayer<SerpentPlayer>().Level);

        // 소환수에 저장할 피해. 게임이 소환 공격력 보너스를 매번 곱하므로, 이미 곱해진 만큼을 미리 빼 둠
        public static int MinionOriginalDamage(Player player, int weaponDamage, int count)
        {
            StatModifier bonus = player.GetTotalDamage(DamageClass.Summon);
            float scale = Math.Max(0.01f, bonus.Additive * bonus.Multiplicative);
            return Math.Max(1, (int)Math.Round(weaponDamage * MinionRatio(player, count) / scale));
        }
        const int ManaCost = 0;   // 소환 마나 소모 (필요하면 올리세요)

        public override void SetStaticDefaults()
        {
            ItemID.Sets.GamepadWholeScreenUseRange[Type] = true;
            ItemID.Sets.LockOnIgnoresCollision[Type] = true;
            ItemID.Sets.StaffMinionSlotsRequired[Type] = 1f;   // 소환 칸 1개 사용
            // 우클릭을 꾹 누르고 있으면 채찍을 계속 휘두름 (바닐라는 우클릭 연속 사용을 이 목록의 아이템만 허용)
            ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
        }

        public override void SetDefaults()
        {
            base.SetDefaults();
            Item.DamageType = DamageClass.Summon;
            Item.noMelee = true;
            Item.useStyle = ItemUseStyleID.Swing;
            Item.autoReuse = false;          // 한 번 누를 때마다 한 마리씩
            Item.mana = ManaCost;
            Item.width = 56;
            Item.height = 56;
            Item.UseSound = SoundID.Item44;
            Item.buffType = ModContent.BuffType<SerpentMinionBuff>();
            Item.shoot = ModContent.ProjectileType<serpent_minion>();
            Item.shootSpeed = 0f;
        }

        public override void ModifyShootStats(Player player, ref Vector2 position, ref Vector2 velocity, ref int type, ref int damage, ref float knockback)
        {
            if (player.altFunctionUse != 2)
                position = Main.MouseWorld;
        }

        // ===== 우클릭: 채찍 (레벨이 오를수록 사거리 증가, 맞은 적은 소환수 표적 + 소환수 피해 증가) =====
        protected override int AltHoldType => ModContent.ProjectileType<serpent_whip>();
        protected override string AltTooltip =>
            L.F("tip.alt.summon", (int)(SerpentAlt.WhipTagBonus * 100), SerpentAlt.WhipRangeMult(Main.LocalPlayer.GetModPlayer<SerpentPlayer>().Level) * SerpentAlt.WhipLengthMul);

        protected override void SetAltUse()
        {
            Item.useStyle = ItemUseStyleID.Swing;
            Item.noUseGraphic = true;
            Item.noMelee = true;
            Item.autoReuse = true;
            Item.channel = false;
            Item.UseSound = SoundID.Item152;
            Item.shoot = AltHoldType;
        }

        protected override bool CanStartAlt(Player player) => player.ownedProjectileCounts[AltHoldType] < 1;

        protected override bool ShootAlt(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 velocity, int damage, float knockback)
        {
            // 채찍 사거리는 '발사 속도 x 기본 사용 시간'에 비례 (바닐라 방식)
            int level = player.GetModPlayer<SerpentPlayer>().Level;
            float sampleAnim = Terraria.ID.ContentSamples.ItemsByType[Item.type].useAnimation;
            float speed = SerpentAlt.WhipBaseReach * SerpentAlt.WhipRangeMult(level) / (sampleAnim * 2f);
            Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);
            Projectile.NewProjectile(source, player.MountedCenter, dir * speed, AltHoldType,
                (int)(damage * SerpentAlt.WhipDamageRatio), knockback, player.whoAmI);
            return false;
        }

        public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
        {
            if (player.altFunctionUse == 2)
                return ShootAlt(player, source, velocity, damage, knockback);

            player.AddBuff(Item.buffType, 2);

            int count = player.ownedProjectileCounts[type] + 1;
            int minionDamage = (int)(damage * MinionRatio(player, count));
            Projectile p = Projectile.NewProjectileDirect(source, position, Vector2.Zero, type, minionDamage, knockback, Main.myPlayer);
            p.originalDamage = MinionOriginalDamage(player, damage, count);
            return false;
        }

        public override void ModifyTooltips(List<TooltipLine> tooltips)
        {
            base.ModifyTooltips(tooltips);

            foreach (TooltipLine line in tooltips)
            {
                if (line.Name == "SerpentPassive")
                    line.Text = L.F("tip.passive.summon", (int)(SerpentForm.ProvidenceChance * 100), (int)(QuenchMarkNPC.DamageBonus * 100));
            }
            tooltips.Add(new TooltipLine(Mod, "SerpentForm",
                L.F("form.line.summon", (int)Math.Round(MinionRatio(Main.LocalPlayer, Main.LocalPlayer.ownedProjectileCounts[ModContent.ProjectileType<serpent_minion>()]) * 100))));
        }

        public override void AddRecipes() { }
    }
}
