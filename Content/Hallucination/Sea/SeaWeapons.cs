using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using fisola.Content.Locale;

namespace fisola.Content.Hallucination.Sea
{
    // ================================================================
    //  정보의 바다 보스 무기(심해의 자장가, 식지 않는 톱날)가 함께 쓰는 것들
    // ================================================================

    // 플레이어의 탄: 보스의 탄(SeaProjectile)에서 그리기 도구만 빌리고 적을 때리게 바꿈
    public abstract class SeaShot : SeaProjectile
    {
        protected Player Owner => Main.player[Projectile.owner];

        // hitEvery: 같은 적을 다시 때리기까지의 틱 (-1이면 한 번만)
        protected void Friendly(int size, int time, DamageClass type, int hitEvery)
        {
            Common(size, time);
            Projectile.hostile = false;
            Projectile.friendly = true;
            Projectile.DamageType = type;
            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = hitEvery;
        }

        // 가장 가까운 적 (없으면 null)
        protected NPC Nearest(Vector2 from, float range)
        {
            NPC best = null;
            foreach (NPC n in Main.ActiveNPCs)
            {
                float d = Vector2.Distance(n.Center, from);
                if (d < range && n.CanBeChasedBy(this))
                {
                    range = d;
                    best = n;
                }
            }
            return best;
        }
    }

    // 소환수의 공통 부분: 버프 확인, 무리 속 자리, 표적 찾기, 주인 곁으로 돌아가기
    public abstract class SeaMinion : SeaShot
    {
        const float DetectRange = 1100f, LeashRange = 1800f, TeleportRange = 2400f;

        protected abstract int Buff { get; }
        protected abstract void Fight(NPC target, float angle);

        public override void SetStaticDefaults()
        {
            Main.projFrames[Type] = 4;
            Main.projPet[Type] = true;
            ProjectileID.Sets.MinionSacrificable[Type] = true;
            ProjectileID.Sets.MinionTargettingFeature[Type] = true;
            ProjectileID.Sets.CultistIsResistantTo[Type] = true;
        }

        protected void Minion(int size, int hitEvery)
        {
            Friendly(size, 18000, DamageClass.Summon, hitEvery);
            Projectile.netImportant = true;
            Projectile.minion = true;
            Projectile.minionSlots = 1f;
        }

        public override bool? CanCutTiles() => false;
        public override Color? GetAlpha(Color lightColor) => Color.White;

        public override void AI()
        {
            Player owner = Owner;
            if (!owner.active || owner.dead)
            {
                owner.ClearBuff(Buff);
                return;
            }
            if (owner.HasBuff(Buff))
                Projectile.timeLeft = 2;
            if (++Projectile.frameCounter >= 7)
            {
                Projectile.frameCounter = 0;
                Projectile.frame = (Projectile.frame + 1) % 4;
            }

            // 같은 주인의 소환수끼리 자리를 나눔
            int order = 0, total = 0;
            foreach (Projectile o in Main.ActiveProjectiles)
                if (o.type == Type && o.owner == Projectile.owner)
                {
                    if (o.whoAmI < Projectile.whoAmI) order++;
                    total++;
                }
            float angle = MathHelper.TwoPi * order / Math.Max(1, total) + Main.GameUpdateCount * 0.03f;

            NPC target = Target(owner);
            if (target != null)
                Fight(target, angle);
            else
            {
                Vector2 dest = owner.Center + new Vector2(0f, -76f) + angle.ToRotationVector2() * new Vector2(66f, 22f);
                if (Vector2.Distance(Projectile.Center, owner.Center) > TeleportRange)
                {
                    Projectile.Center = dest;
                    Projectile.netUpdate = true;
                }
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, Limit((dest - Projectile.Center) * 0.15f, 30f), 0.2f);
                Idle();
            }
            if (Projectile.owner == Main.myPlayer && Main.GameUpdateCount % 30 == (uint)(Projectile.whoAmI % 30))
                Projectile.netUpdate = true;
        }

        protected virtual void Idle() { }

        protected static Vector2 Limit(Vector2 v, float max) => v.Length() > max ? v / v.Length() * max : v;

        NPC Target(Player owner)
        {
            if (Vector2.Distance(Projectile.Center, owner.Center) > LeashRange)
                return null;
            if (owner.HasMinionAttackTargetNPC)
            {
                NPC marked = Main.npc[owner.MinionAttackTargetNPC];
                if (marked.CanBeChasedBy(this) && Vector2.Distance(marked.Center, owner.Center) < LeashRange)
                    return marked;
            }
            return Nearest(owner.Center, DetectRange);
        }
    }

    // 소환수가 있는 동안 이어지는 버프. 글은 buff.(클래스 이름).name / .tip
    public abstract class SeaMinionBuff : ModBuff
    {
        protected abstract int Minion { get; }

        public override void SetStaticDefaults()
        {
            Main.buffNoSave[Type] = true;
            Main.buffNoTimeDisplay[Type] = true;
        }

        public override void ModifyBuffText(ref string buffName, ref string tip, ref int rare)
        {
            buffName = L.Safe("buff." + Name + ".name");
            tip = L.Safe("buff." + Name + ".tip");
        }

        public override void Update(Player player, ref int buffIndex)
        {
            if (player.ownedProjectileCounts[Minion] > 0)
                player.buffTime[buffIndex] = 18000;
            else
            {
                player.DelBuff(buffIndex);
                buffIndex--;
            }
        }
    }
}
