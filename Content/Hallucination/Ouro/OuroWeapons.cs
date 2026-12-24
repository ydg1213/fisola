using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using fisola.Content.Hallucination.Boss;
using fisola.Content.Locale;
using fisola.Content.Skill;

namespace fisola.Content.Hallucination.Ouro
{
    // ================================================================
    //  [꼬리를 문 이빨] 우로보로스의 무기 (성장하지 않음)
    //   인벤토리에서 우클릭하면 근접 → 원거리 → 마법 → 소환 순서로 바뀝니다.
    //   네 형태 모두 '나갔다가 처음 자리로 돌아온다'는 하나의 움직임을 씁니다.
    // ================================================================
    public abstract class OuroWeapon : LocalizedItem
    {
        protected abstract int NextForm { get; }
        protected abstract int TopPrefix { get; }        // 이 형태의 가장 좋은 접두사
        protected abstract void SetForm();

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
                Item.Prefix(SerpentForm.IsTopPrefix(prefix) ? ((OuroWeapon)Item.ModItem).TopPrefix : prefix);
            SoundEngine.PlaySound(SoundID.Item37 with { Pitch = 0.3f });
        }

        protected override IEnumerable<(string, Color?)> Tip()
        {
            yield return (L.T("tip." + Name), null);
            yield return (L.T("tip.OuroRing.switch"), new Color(130, 235, 255));
            yield return (L.T("tip.OuroRing.flavor"), new Color(225, 190, 150));
        }
    }

    // ----- 근접: 고리를 던짐. 커서 근처에서 맴돌며 갈다가 돌아옴 -----
    public class OuroRing : OuroWeapon
    {
        protected override int NextForm => ModContent.ItemType<OuroRingRanged>();
        protected override int TopPrefix => SerpentForm.PrefixGodly;   // 던지는 근접 무기에는 Legendary가 붙지 않음

        protected override void SetForm()
        {
            Item.damage = 310;
            Item.DamageType = DamageClass.MeleeNoSpeed;
            Item.useTime = Item.useAnimation = 24;
            Item.useStyle = ItemUseStyleID.Swing;
            Item.noUseGraphic = true;
            Item.UseSound = SoundID.Item1;
            Item.shoot = ModContent.ProjectileType<OuroRingBlade>();
            Item.shootSpeed = 24f;
        }

        public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
        {
            float reach = MathHelper.Clamp(Vector2.Distance(Main.MouseWorld, position), 120f, 760f);
            Projectile.NewProjectile(source, position, velocity, type, damage, knockback, player.whoAmI, 0f, 0f, reach);
            return false;
        }
    }

    // ----- 원거리: 비늘 세 개. 끝까지 날아간 비늘이 되돌아오며 한 번 더 꿰뚫음 -----
    public class OuroRingRanged : OuroWeapon
    {
        const float Spread = 0.07f;
        protected override int NextForm => ModContent.ItemType<OuroRingMagic>();
        protected override int TopPrefix => SerpentForm.PrefixUnreal;

        protected override void SetForm()
        {
            Item.damage = 98;
            Item.DamageType = DamageClass.Ranged;
            Item.useTime = Item.useAnimation = 10;
            Item.useStyle = ItemUseStyleID.Shoot;
            Item.UseSound = SoundID.Item17;
            Item.shoot = ModContent.ProjectileType<OuroScale>();
            Item.shootSpeed = 21f;
        }

        public override Vector2? HoldoutOffset() => new Vector2(-6f, 0f);

        public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
        {
            for (int i = -1; i <= 1; i++)
                Projectile.NewProjectile(source, position, velocity.RotatedBy(i * Spread), type, damage, knockback, player.whoAmI);
            return false;
        }
    }

    // ----- 마법: 커서 자리에 눈 여덟 개가 고리로 나타나 안쪽으로 조여듦 -----
    public class OuroRingMagic : OuroWeapon
    {
        const int Eyes = 8;
        protected override int NextForm => ModContent.ItemType<OuroRingSummon>();
        protected override int TopPrefix => SerpentForm.PrefixMythical;

        protected override void SetForm()
        {
            Item.damage = 175;
            Item.DamageType = DamageClass.Magic;
            Item.mana = 16;
            Item.useTime = Item.useAnimation = 26;
            Item.useStyle = ItemUseStyleID.Shoot;
            Item.UseSound = SoundID.Item8;
            Item.shoot = ModContent.ProjectileType<OuroEye>();
            Item.shootSpeed = 1f;
        }

        public override Vector2? HoldoutOffset() => new Vector2(-6f, 0f);

        public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
        {
            float start = Main.rand.NextFloat(MathHelper.TwoPi);
            for (int i = 0; i < Eyes; i++)
            {
                float a = start + MathHelper.TwoPi * i / Eyes;
                Projectile.NewProjectile(source, Main.MouseWorld + a.ToRotationVector2() * OuroEye.StartRadius, Vector2.Zero, type, damage, knockback,
                    player.whoAmI, Main.MouseWorld.X, Main.MouseWorld.Y, a);
            }
            return false;
        }
    }

    // ----- 소환: 작은 우로보로스가 적을 둘러싸고 조임 -----
    public class OuroRingSummon : OuroWeapon
    {
        protected override int NextForm => ModContent.ItemType<OuroRing>();
        protected override int TopPrefix => SerpentForm.PrefixGodly;

        public override void SetStaticDefaults()
        {
            base.SetStaticDefaults();
            ItemID.Sets.StaffMinionSlotsRequired[Type] = 1f;
            ItemID.Sets.GamepadWholeScreenUseRange[Type] = true;
        }

        protected override void SetForm()
        {
            Item.damage = 150;
            Item.DamageType = DamageClass.Summon;
            Item.mana = 10;
            Item.useTime = Item.useAnimation = 30;
            Item.useStyle = ItemUseStyleID.HoldUp;
            Item.UseSound = SoundID.Item44;
            Item.shoot = ModContent.ProjectileType<OuroMinion>();
            Item.buffType = ModContent.BuffType<OuroMinionBuff>();
        }

        public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
        {
            player.AddBuff(Item.buffType, 2);
            Projectile proj = Projectile.NewProjectileDirect(source, Main.MouseWorld, Vector2.Zero, type, damage, knockback, player.whoAmI);
            proj.originalDamage = Item.damage;
            return false;
        }
    }

    // ================= 투사체 =================

    // ai[0] 0 나감 / 1 맴돎 / 2 돌아옴, ai[1] 타이머, ai[2] 나아갈 거리
    public class OuroRingBlade : ModProjectile
    {
        const int SpinTicks = 34;
        const float ReturnSpeed = 30f;

        public override void SetStaticDefaults()
        {
            ProjectileID.Sets.TrailCacheLength[Type] = 6;
            ProjectileID.Sets.TrailingMode[Type] = 2;
        }

        public override void SetDefaults()
        {
            Projectile.width = 64;
            Projectile.height = 64;
            Projectile.friendly = true;
            Projectile.DamageType = DamageClass.MeleeNoSpeed;
            Projectile.penetrate = -1;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.timeLeft = 300;
            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = 10;
        }

        public override void AI()
        {
            Player owner = Main.player[Projectile.owner];
            Projectile.ai[1]++;
            Projectile.rotation += 0.42f * (Projectile.velocity.X < 0 ? -1 : 1);
            if (Projectile.ai[0] == 0)
            {
                Projectile.ai[2] -= Projectile.velocity.Length();
                if (Projectile.ai[2] <= 0)
                {
                    Projectile.ai[0] = 1;
                    Projectile.ai[1] = 0;
                }
            }
            else if (Projectile.ai[0] == 1)
            {
                Projectile.velocity *= 0.75f;
                if (Projectile.ai[1] >= SpinTicks)
                    Projectile.ai[0] = 2;
            }
            else
            {
                Vector2 to = owner.Center - Projectile.Center;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, to.SafeNormalize(Vector2.Zero) * ReturnSpeed, 0.2f);
                if (!owner.active || owner.dead || to.Length() < 40f)
                    Projectile.Kill();
            }
            Lighting.AddLight(Projectile.Center, 0.6f, 0.5f, 0.25f);
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D tex = TextureAssets.Projectile[Type].Value;
            for (int i = Projectile.oldPos.Length - 1; i > 0; i--)
                Main.EntitySpriteDraw(tex, Projectile.oldPos[i] + Projectile.Size / 2f - Main.screenPosition, null, new Color(255, 210, 120, 0) * (0.35f * (1f - i / 6f)),
                    Projectile.oldRot[i], tex.Size() / 2f, 1f, SpriteEffects.None, 0);
            Main.EntitySpriteDraw(tex, Projectile.Center - Main.screenPosition, null, Color.White, Projectile.rotation, tex.Size() / 2f, 1f, SpriteEffects.None, 0);
            return false;
        }
    }

    public class OuroScale : ModProjectile
    {
        const int OutTicks = 34;
        public override string Texture => "fisola/Content/Hallucination/Ouro/OuroShot";

        public override void SetStaticDefaults() => Main.projFrames[Type] = 2;

        public override void SetDefaults()
        {
            Projectile.width = 16;
            Projectile.height = 16;
            Projectile.friendly = true;
            Projectile.DamageType = DamageClass.Ranged;
            Projectile.penetrate = -1;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.timeLeft = 180;
            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = -1;   // 갈 때 한 번, 올 때 한 번
        }

        public override void AI()
        {
            Player owner = Main.player[Projectile.owner];
            if (++Projectile.ai[0] == OutTicks)
                Projectile.ResetLocalNPCHitImmunity();
            if (Projectile.ai[0] > OutTicks)
            {
                Vector2 to = owner.Center - Projectile.Center;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, to.SafeNormalize(Vector2.Zero) * 26f, 0.16f);
                if (!owner.active || owner.dead || to.Length() < 30f)
                    Projectile.Kill();
            }
            Projectile.rotation = Projectile.velocity.ToRotation();
            Lighting.AddLight(Projectile.Center, 0.35f, 0.3f, 0.15f);
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D tex = TextureAssets.Projectile[Type].Value;
            Rectangle frame = tex.Frame(1, 2, 0, OuroShot.Scale);
            for (int i = 2; i >= 0; i--)
                Main.EntitySpriteDraw(tex, Projectile.Center - Projectile.velocity * i * 0.6f - Main.screenPosition, frame,
                    i == 0 ? Color.White : new Color(120, 230, 255, 0) * (0.4f / i), Projectile.rotation, frame.Size() / 2f, 0.9f, SpriteEffects.None, 0);
            return false;
        }
    }

    // ai[0], ai[1] 고리의 중심, ai[2] 각도
    public class OuroEye : ModProjectile
    {
        public const float StartRadius = 170f;
        const int CloseTicks = 34;
        public override string Texture => "fisola/Content/Hallucination/Ouro/OuroShot";

        public override void SetStaticDefaults() => Main.projFrames[Type] = 2;

        public override void SetDefaults()
        {
            Projectile.width = 26;
            Projectile.height = 26;
            Projectile.friendly = true;
            Projectile.DamageType = DamageClass.Magic;
            Projectile.penetrate = 2;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.timeLeft = CloseTicks * 2;
            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = -1;
        }

        public override bool ShouldUpdatePosition() => false;

        public override void AI()
        {
            // 안쪽으로 조여들었다가 처음 거리로 다시 풀려남
            float t = 1f - Projectile.timeLeft / (float)(CloseTicks * 2);
            float radius = StartRadius * Math.Abs((float)Math.Cos(t * MathHelper.Pi));
            Projectile.ai[2] += 0.05f;
            Vector2 center = new Vector2(Projectile.ai[0], Projectile.ai[1]);
            Projectile.Center = center + Projectile.ai[2].ToRotationVector2() * radius;
            Projectile.rotation = (center - Projectile.Center).ToRotation();
            Projectile.Opacity = Math.Min(1f, Math.Min(t * 6f, (1f - t) * 4f));
            Lighting.AddLight(Projectile.Center, 0.5f, 0.3f, 0.45f);
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D tex = TextureAssets.Projectile[Type].Value;
            Rectangle frame = tex.Frame(1, 2, 0, OuroShot.Eye);
            Vector2 at = Projectile.Center - Main.screenPosition;
            Main.EntitySpriteDraw(tex, at, frame, new Color(255, 120, 200, 0) * 0.5f * Projectile.Opacity, Projectile.rotation, frame.Size() / 2f, 1.4f, SpriteEffects.None, 0);
            Main.EntitySpriteDraw(tex, at, frame, Color.White * Projectile.Opacity, Projectile.rotation, frame.Size() / 2f, 1.1f, SpriteEffects.None, 0);
            return false;
        }
    }

    public class OuroMinionBuff : ModBuff
    {
        public override void SetStaticDefaults()
        {
            Main.buffNoSave[Type] = true;
            Main.buffNoTimeDisplay[Type] = true;
        }

        public override void ModifyBuffText(ref string buffName, ref string tip, ref int rare)
        {
            buffName = L.Safe("buff.ouroMinion.name");
            tip = L.Safe("buff.ouroMinion.tip");
        }

        public override void Update(Player player, ref int buffIndex)
        {
            if (player.ownedProjectileCounts[ModContent.ProjectileType<OuroMinion>()] > 0)
                player.buffTime[buffIndex] = 18000;
            else
            {
                player.DelBuff(buffIndex);
                buffIndex--;
            }
        }
    }

    // 소환수: 작은 고리. 적을 가운데에 두고 맴돌며 조임
    public class OuroMinion : ModProjectile
    {
        const float DetectRange = 1100f, LeashRange = 1800f;

        public override void SetStaticDefaults()
        {
            Main.projPet[Type] = true;
            ProjectileID.Sets.MinionSacrificable[Type] = true;
            ProjectileID.Sets.MinionTargettingFeature[Type] = true;
            ProjectileID.Sets.CultistIsResistantTo[Type] = true;
        }

        public override void SetDefaults()
        {
            Projectile.width = 46;
            Projectile.height = 46;
            Projectile.friendly = true;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.netImportant = true;
            Projectile.minion = true;
            Projectile.minionSlots = 1f;
            Projectile.penetrate = -1;
            Projectile.DamageType = DamageClass.Summon;
            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = 15;
        }

        public override bool? CanCutTiles() => false;
        public override bool MinionContactDamage() => true;

        public override void AI()
        {
            Player owner = Main.player[Projectile.owner];
            if (!owner.active || owner.dead)
            {
                owner.ClearBuff(ModContent.BuffType<OuroMinionBuff>());
                return;
            }
            if (owner.HasBuff(ModContent.BuffType<OuroMinionBuff>()))
                Projectile.timeLeft = 2;

            Projectile.rotation += 0.12f;
            Lighting.AddLight(Projectile.Center, 0.35f, 0.3f, 0.15f);

            // 같은 주인의 고리끼리 자리를 나눔
            int order = 0, total = 0;
            foreach (Projectile o in Main.ActiveProjectiles)
                if (o.type == Type && o.owner == Projectile.owner)
                {
                    if (o.whoAmI < Projectile.whoAmI) order++;
                    total++;
                }
            float angle = MathHelper.TwoPi * order / Math.Max(1, total) + Main.GameUpdateCount * 0.07f;

            NPC target = FindTarget(owner);
            if (target != null)
            {
                float r = Math.Min(90f, (target.width + target.height) * 0.2f);
                Vector2 dest = target.Center + target.velocity + angle.ToRotationVector2() * r;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, Limit((dest - Projectile.Center) * 0.35f, 44f), 0.35f);
            }
            else
            {
                Vector2 dest = owner.Center + new Vector2(0f, -70f) + angle.ToRotationVector2() * new Vector2(60f, 22f);
                if (Vector2.Distance(Projectile.Center, owner.Center) > 2400f)
                {
                    Projectile.Center = dest;
                    Projectile.netUpdate = true;
                }
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, Limit((dest - Projectile.Center) * 0.15f, 30f), 0.2f);
            }
            if (Projectile.owner == Main.myPlayer && Main.GameUpdateCount % 30 == (uint)(Projectile.whoAmI % 30))
                Projectile.netUpdate = true;
        }

        static Vector2 Limit(Vector2 v, float max) => v.Length() > max ? v / v.Length() * max : v;

        NPC FindTarget(Player owner)
        {
            if (Vector2.Distance(Projectile.Center, owner.Center) > LeashRange)
                return null;
            if (owner.HasMinionAttackTargetNPC)
            {
                NPC marked = Main.npc[owner.MinionAttackTargetNPC];
                if (marked.CanBeChasedBy(this) && Vector2.Distance(marked.Center, owner.Center) < LeashRange)
                    return marked;
            }
            NPC best = null;
            float bestDist = DetectRange;
            foreach (NPC n in Main.ActiveNPCs)
            {
                float d = Vector2.Distance(n.Center, owner.Center);
                if (d < bestDist && n.CanBeChasedBy(this))
                {
                    bestDist = d;
                    best = n;
                }
            }
            return best;
        }

        public override Color? GetAlpha(Color lightColor) => Color.White;
    }
}
