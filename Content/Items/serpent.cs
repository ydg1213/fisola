using fisola.Content.Locale;
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria.Audio;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using fisola.Content.Projectiles;
using fisola.Content.Skill;
using fisola.Content.Quest;


namespace fisola.Items
{
    public class serpent : ModItem
    {
        // 이 무기의 형태. 형태를 바꾸는 자식 클래스(총·지팡이·소환)가 override 합니다.
        // 형태 판정은 항상 SerpentForm.KindOf / SerpentForm.Is 를 거칩니다.
        public virtual SerpentFormKind Form => SerpentFormKind.Sword;

        public override string Texture => "fisola/Content/Items/serpent";

        // ===== 조정하기 쉬운 숫자들 =====
        public const float SmallDamageRatio = 0.6f;
        public const float BigDamageRatio = 2.0f;
        public const float FanStepDegrees = 20f;
        public const float BigFanStepDegrees = 20f;   // 레벨 9 이후 큰 검기가 여러 개일 때 간격
        public const int ComboResetTicks = 45;
        public const int Level9ExtraSlashes = 2;      // 레벨 9부터 추가되는 검기 수
        public const float BaseRangeMultiplier = 2f;  // 모든 레벨에 적용되는 기본 사거리 배율

        private int comboStep;
        private uint lastShootTick;

        public override void SetDefaults()
        {
            Item.damage = SerpentProgress.BaseDamage;
            Item.DamageType = DamageClass.Melee;
            Item.width = 55;
            Item.height = 64;
            Item.useTime = 20;
            Item.useAnimation = 20;
            Item.useStyle = ItemUseStyleID.Swing;
            Item.knockBack = 5f;
            Item.value = Item.sellPrice(silver: 50);
            Item.rare = ItemRarityID.Blue;
            Item.UseSound = SoundID.Item1;
            Item.autoReuse = true;

            Item.shoot = ModContent.ProjectileType<small_slash>();
            Item.shootSpeed = 11f;
        }

        // ===== 우클릭 =====
        // 우클릭은 형태마다 '들고 있는 투사체'를 하나 소환해서 처리합니다 (SerpentAltAttacks.cs).
        // 검: 차징 후 거대 검기 / 총: 차징 후 좌클릭 연사 / 지팡이: 캐스팅 후 레이저 / 삼지창: 채찍
        protected virtual int AltHoldType => ModContent.ProjectileType<SerpentSwordCharge>();
        protected virtual string AltTooltip =>
            L.F("tip.alt.sword", (int)(SerpentAlt.WaveDamageRatio * 100));

        public override bool AltFunctionUse(Player player) => true;

        // 우클릭과 좌클릭은 사용 방식이 달라서, 쓸 때마다 아이템 설정을 바꿔 끼웁니다.
        // (접두사가 바꾸는 값(속도, 마나, 탄속)은 건드리지 않음)
        bool useSnapTaken;
        int snapStyle, snapShoot;
        bool snapNoGraphic, snapNoMelee, snapAuto, snapChannel;
        SoundStyle? snapSound;

        protected void ApplyUseMode(bool alt)
        {
            if (!useSnapTaken)
            {
                snapStyle = Item.useStyle; snapShoot = Item.shoot;
                snapNoGraphic = Item.noUseGraphic; snapNoMelee = Item.noMelee;
                snapAuto = Item.autoReuse; snapChannel = Item.channel; snapSound = Item.UseSound;
                useSnapTaken = true;
            }
            Item.useStyle = snapStyle; Item.shoot = snapShoot;
            Item.noUseGraphic = snapNoGraphic; Item.noMelee = snapNoMelee;
            Item.autoReuse = snapAuto; Item.channel = snapChannel; Item.UseSound = snapSound;

            if (alt)
                SetAltUse();
        }

        // 우클릭할 때의 아이템 설정 (기본: 손에 든 투사체가 무기를 그림)
        protected virtual void SetAltUse()
        {
            Item.useStyle = ItemUseStyleID.Shoot;
            Item.noUseGraphic = true;
            Item.noMelee = true;
            Item.autoReuse = false;
            Item.channel = false;
            Item.UseSound = null;
            Item.shoot = AltHoldType;
        }

        protected virtual bool CanStartAlt(Player player) =>
            player.ownedProjectileCounts[AltHoldType] < 1 && player.GetModPlayer<SerpentAltPlayer>().Cooldown <= 0;

        public override bool CanUseItem(Player player)
        {
            bool alt = player.altFunctionUse == 2;
            ApplyUseMode(alt);
            if (alt)
                return CanStartAlt(player);
            return true;
        }

        // 우클릭에는 마나를 쓰지 않음 (레이저는 쏘는 동안 따로 마나를 씀)
        public override void ModifyManaCost(Player player, ref float reduce, ref float mult)
        {
            if (player.altFunctionUse == 2)
                mult = 0f;
        }

        // 우클릭: 들고 있는 투사체 소환
        protected virtual bool ShootAlt(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 velocity, int damage, float knockback)
        {
            Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);
            Projectile.NewProjectile(source, player.MountedCenter, dir, AltHoldType, damage, knockback, player.whoAmI);
            return false;
        }

        public override void HoldItem(Player player)
        {
            if (player.whoAmI != Main.myPlayer)
                return;

            int mascotType = ModContent.ProjectileType<mascot>();
            if (player.ownedProjectileCounts[mascotType] < 1)
            {
                Projectile.NewProjectile(player.GetSource_ItemUse(Item), player.Center, Vector2.Zero, mascotType, 0, 0f, player.whoAmI);
            }
        }

        // 레벨에 맞는 공격력으로 맞춤 (표의 값이 최종 기본 공격력)
        public override void ModifyWeaponDamage(Player player, ref StatModifier damage)
        {
            int level = player.GetModPlayer<SerpentPlayer>().Level;
            damage.Base += SerpentProgress.GetDamage(level) - Item.damage;

            // 스킬 버프 중 무기 공격력 +50%
            if (player.HasBuff<SerpentSurgeBuff>())
            {
                bool boosted = player.GetModPlayer<QuestPlayer>().IsDone(QuestLine.OldDuke);
                damage += boosted ? SerpentSkillPlayer.BoostedBuffDamage : SerpentSkillPlayer.BuffDamage;
            }
        }

        public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
        {
            if (player.altFunctionUse == 2)
                return ShootAlt(player, source, velocity, damage, knockback);

            if (Main.GameUpdateCount - lastShootTick > ComboResetTicks)
                comboStep = 0;
            lastShootTick = Main.GameUpdateCount;

            int level = player.GetModPlayer<SerpentPlayer>().Level;
            int extra = level >= 9 ? Level9ExtraSlashes : 0;                    // 레벨 9: 개수 증가
            float range = BaseRangeMultiplier * (level >= 6 ? SerpentProgress.RangeMultiplier : 1f);   // 레벨 6: 사거리 증가

            int smallType = ModContent.ProjectileType<small_slash>();
            int bigType = ModContent.ProjectileType<big_slash>();

            Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);
            Vector2 spawn = player.MountedCenter + dir * 24f;

            int smallDamage = (int)(damage * SmallDamageRatio);
            int bigDamage = (int)(damage * BigDamageRatio);

            switch (comboStep)
            {
                case 0: // 1타
                    Fan(source, spawn, dir, smallType, 3 + extra, FanStepDegrees, 11f, smallDamage, knockback, range);
                    break;

                case 1: // 2타
                    Fan(source, spawn, dir, smallType, 5 + extra, FanStepDegrees, 11f, smallDamage, knockback, range);
                    break;

                default: // 3타: 큰 검기가 늘어남 (small 4개는 그대로)
                    Fan(source, spawn, dir, bigType, 1 + extra, BigFanStepDegrees, 9f, bigDamage, knockback * 1.5f, range);
                    Fan(source, spawn, dir, smallType, 4, 30f, 11f, smallDamage, knockback, range);
                    break;
            }

            comboStep = (comboStep + 1) % 3;
            return false;
        }

        private void Fan(IEntitySource source, Vector2 pos, Vector2 dir, int type, int count, float stepDegrees, float speed, int dmg, float kb, float rangeMult)
        {
            for (int i = 0; i < count; i++)
            {
                float offset = MathHelper.ToRadians((i - (count - 1) / 2f) * stepDegrees);
                // 사거리는 처음 속도에 비례하므로 속도에 배율을 곱함
                Vector2 vel = dir.RotatedBy(offset) * speed * rangeMult;
                Projectile.NewProjectile(source, pos, vel, type, dmg, kb, Main.myPlayer);
            }
        }
	public override void OnHitNPC(Player player, NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (player.GetModPlayer<SerpentPlayer>().Has(SerpentProgress.ProvidenceKey))
                QuenchMarkNPC.Mark(target);
        }


        // 툴팁: 현재 레벨 + 다음 레벨을 위한 보스
        public override void ModifyTooltips(List<TooltipLine> tooltips)
        {
            var mp = Main.LocalPlayer.GetModPlayer<SerpentPlayer>();
            int level = mp.Level;
            var stages = SerpentProgress.ActiveStages;

            tooltips.Add(new TooltipLine(Mod, "SerpentLevel", L.F("tip.level", level)));
            tooltips.Add(new TooltipLine(Mod, "SerpentAlt", AltTooltip));

            if (mp.Has(SerpentProgress.ProvidenceKey))
            {
                tooltips.Add(new TooltipLine(Mod, "SerpentPassive",
                    L.F("tip.passive.sword", QuenchMarkNPC.MarkTicks / 60, (int)(QuenchMarkNPC.DamageBonus * 100))));
            }

            int questLine = 0;
            foreach (string line in QuestLine.GetTooltipLines(Main.LocalPlayer))
                tooltips.Add(new TooltipLine(Mod, "SerpentQuest" + questLine++, line));
            if (level - 1 >= stages.Length)
            {
                tooltips.Add(new TooltipLine(Mod, "SerpentNext", L.T("tip.maxLevel")));
                return;
            }

            var next = stages[level - 1];
            var remaining = new List<string>();
            for (int i = 0; i < next.Keys.Length; i++)
            {
                if (!mp.Has(next.Keys[i]))
                    remaining.Add(next.Names[i]);
            }

            tooltips.Add(new TooltipLine(Mod, "SerpentNext",
                L.F("tip.next", next.Level, L.Join(remaining))));
        }

        // 툴팁에 게임 기본 글꼴로 못 그리는 글자(일본어 등)가 있으면 모드 글꼴로 직접 그림
        public override bool PreDrawTooltip(System.Collections.ObjectModel.ReadOnlyCollection<TooltipLine> lines, ref int x, ref int y)
        {
            if (!FText.TooltipNeedsAtlas(lines))
                return true;
            FText.DrawTooltip(Main.spriteBatch, lines, x, y, Item.rare);
            return false;
        }

        public override void AddRecipes()
        {
            CreateRecipe()
                .AddRecipeGroup(RecipeGroupID.Wood, 10)
                .Register();
        }
    }
}