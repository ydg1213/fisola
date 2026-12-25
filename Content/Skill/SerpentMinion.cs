using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using fisola.Content.Hud;
using fisola.Items;

namespace fisola.Content.Skill
{
    public class SerpentMinionBuff : ModBuff
    {
        // 바닐라 아이콘 사용 (직접 만든 아이콘을 쓰려면 이 줄을 지우고 SerpentMinionBuff.png를 넣으세요)
        public override string Texture => "Terraria/Images/Buff_" + BuffID.ImpMinion;

        public override void SetStaticDefaults()
        {
            Main.buffNoSave[Type] = true;
            Main.buffNoTimeDisplay[Type] = true;
        }

        public override void Update(Player player, ref int buffIndex)
        {
            if (player.ownedProjectileCounts[ModContent.ProjectileType<serpent_minion>()] > 0)
                player.buffTime[buffIndex] = 18000;
            else
            {
                player.DelBuff(buffIndex);
                buffIndex--;
            }
        }
    }

    // 적에게 직접 부딪히는 소환수. 이미지(serpent_minion.png)는 세로로 4프레임: 0~1 대기, 2~3 공격
    public class serpent_minion : ModProjectile
    {
        public override string Texture => "fisola/Content/Projectiles/serpent_minion";

        // ===== 조정하기 쉬운 값들 =====
        const int AttackCycleTicks = 20;     // 공격 한 번에 걸리는 시간 (검의 사용 속도 20틱과 같음)
        const int DashTicks = 9;             // 주기 중 돌진하는 시간
        const float SpeedMul = 2.5f;          // 이동 속도 배율 (빠른 보스를 따라가도록)
        const float DashSpeed = 17f * SpeedMul;
        const float ReturnSpeed = 12f * SpeedMul;
        const float FollowSpeed = 14f * SpeedMul;   // 주인 곁으로 돌아가는 최고 속도
        const float AttackHoverRange = 90f;  // 돌진 전 적에서 떨어져 있는 거리
        const float DetectRange = 800f;      // 적을 찾는 거리 (주인 기준)
        const float LeashRange = 1400f;      // 이보다 멀어지면 주인에게 돌아옴
        const int ProjFrames = 4;

        ref float Timer => ref Projectile.ai[0];     // 공격 주기 타이머
        ref float DashDirX => ref Projectile.localAI[0];
        ref float DashDirY => ref Projectile.localAI[1];

        public override void SetStaticDefaults()
        {
            Main.projFrames[Type] = ProjFrames;
            ProjectileID.Sets.MinionSacrificable[Type] = true;
            ProjectileID.Sets.MinionTargettingFeature[Type] = true;
            ProjectileID.Sets.CultistIsResistantTo[Type] = true;
        }

        public override void SetDefaults()
        {
            Projectile.width = 44;
            Projectile.height = 44;
            Projectile.friendly = true;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.netImportant = true;
            Projectile.minion = true;
            Projectile.minionSlots = 1f;
            Projectile.penetrate = -1;
            Projectile.DamageType = DamageClass.Summon;
            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = AttackCycleTicks;
        }

        public override bool? CanCutTiles() => false;
        public override bool MinionContactDamage() => true;
        public override Color? GetAlpha(Color lightColor) => Color.White;

        public override void AI()
        {
            Player owner = Main.player[Projectile.owner];
            if (!owner.active || owner.dead)
            {
                owner.ClearBuff(ModContent.BuffType<SerpentMinionBuff>());
                return;
            }
            if (owner.HasBuff(ModContent.BuffType<SerpentMinionBuff>()))
                Projectile.timeLeft = 2;

            RefreshDamage(owner);

            NPC target = FindTarget(owner);
            if (target == null)
                Idle(owner);
            else
                Attack(target);

            Animate(target != null);

            // 멀티플레이: 다른 사람 화면의 소환수 위치가 어긋나지 않게 0.5초마다 맞춤
            if (Projectile.owner == Main.myPlayer && Main.GameUpdateCount % 30 == (uint)(Projectile.whoAmI % 30))
                Projectile.netUpdate = true;
        }

        // 무기 공격력이 바뀌면(레벨, 먹이, 진주 등) 소환수 피해도 따라가도록 갱신
        void RefreshDamage(Player owner)
        {
            if (Projectile.owner != Main.myPlayer || (int)Main.GameUpdateCount % 10 != 0)
                return;

            Item weapon = SerpentForm.Find(owner, SerpentFormKind.Summon);
            if (weapon == null)
                return;

            // 실제 피해(Projectile.damage)는 게임이 originalDamage에 소환 공격력 보너스를 곱해서 정함
            Projectile.originalDamage = serpent_summon.MinionOriginalDamage(owner, owner.GetWeaponDamage(weapon), owner.ownedProjectileCounts[Type]);
        }

        NPC FindTarget(Player owner)
        {
            NPC chosen = null;

            // 주인이 우클릭 등으로 지정한 대상 우선
            if (owner.HasMinionAttackTargetNPC)
            {
                NPC t = Main.npc[owner.MinionAttackTargetNPC];
                if (t.CanBeChasedBy(this) && Vector2.Distance(t.Center, owner.Center) < LeashRange)
                    return t;
            }

            float best = DetectRange;
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.CanBeChasedBy(this))
                    continue;
                float d = Vector2.Distance(npc.Center, owner.Center);
                if (d < best)
                {
                    best = d;
                    chosen = npc;
                }
            }
            return chosen;
        }

        // 주인 주변에 소환수끼리 겹치지 않게 늘어서서 떠 있음
        void Idle(Player owner)
        {
            Timer = 0f;

            int index = 0;
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (p.active && p.owner == Projectile.owner && p.type == Projectile.type && p.whoAmI < Projectile.whoAmI)
                    index++;
            }

            float side = -owner.direction;
            Vector2 home = owner.Center + new Vector2(
                side * (52f + 34f * (index / 2)),
                -46f - 30f * (index % 2) + (float)Math.Sin(Main.GameUpdateCount * 0.06f + index) * 6f);

            Vector2 toHome = home - Projectile.Center;
            float dist = toHome.Length();
            if (dist > LeashRange)
            {
                Projectile.Center = home;
                Projectile.velocity = Vector2.Zero;
            }
            else if (dist > 8f)
            {
                float speed = Math.Min(dist * 0.12f, FollowSpeed);
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, toHome.SafeNormalize(Vector2.Zero) * speed, 0.25f);
            }
            else
            {
                Projectile.velocity *= 0.8f;
            }

            if (Math.Abs(Projectile.velocity.X) > 0.4f)
                Projectile.spriteDirection = Projectile.velocity.X > 0 ? 1 : -1;
            else
                Projectile.spriteDirection = owner.direction;
            Projectile.rotation = 0f;
        }

        // 한 주기(20틱): 앞쪽 DashTicks 동안 돌진 -> 나머지는 거리를 벌려 다시 자세를 잡음
        void Attack(NPC target)
        {
            if (Timer == 0f)
            {
                Vector2 dir = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX);
                DashDirX = dir.X;
                DashDirY = dir.Y;
            }

            if (Timer < DashTicks)
            {
                Vector2 dir = new Vector2(DashDirX, DashDirY);
                // 도중에 적이 움직여도 살짝 따라감
                Vector2 toTarget = (target.Center - Projectile.Center).SafeNormalize(dir);
                dir = Vector2.Lerp(dir, toTarget, 0.25f).SafeNormalize(dir);
                Projectile.velocity = dir * DashSpeed;
            }
            else
            {
                // 적에서 조금 떨어진 위치로 물러남 (적의 위쪽 바깥쪽)
                Vector2 away = (Projectile.Center - target.Center).SafeNormalize(new Vector2(-1f, -0.5f));
                Vector2 anchor = target.Center + (away + new Vector2(0f, -0.4f)).SafeNormalize(Vector2.UnitY * -1f) * AttackHoverRange;
                Vector2 to = anchor - Projectile.Center;
                float speed = Math.Min(to.Length() * 0.25f, ReturnSpeed);
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, to.SafeNormalize(Vector2.Zero) * speed, 0.4f);
            }

            Timer++;
            if (Timer >= AttackCycleTicks)
                Timer = 0f;

            Projectile.spriteDirection = target.Center.X >= Projectile.Center.X ? 1 : -1;
            Projectile.rotation = 0f;
        }

        // 프레임 0~1: 대기 / 2: 돌진 앞부분 / 3: 돌진 뒷부분(베기)
        void Animate(bool attacking)
        {
            if (!attacking)
            {
                Projectile.frame = (int)(Main.GameUpdateCount / 14 % 2);
                return;
            }
            if (Timer < DashTicks)
                Projectile.frame = Timer < DashTicks / 2f ? 2 : 3;
            else
                Projectile.frame = (int)(Main.GameUpdateCount / 10 % 2);
        }

        // 프로비던스 패시브: 표식 없이 확률로 피해 증가
        public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
        {
            if (Projectile.owner == Main.myPlayer)
                SerpentForm.ApplyProvidence(Main.player[Projectile.owner], ref modifiers);

            // 수가 늘어 한 마리의 피해가 줄어든 만큼 적의 방어력도 덜 받음
            modifiers.DefenseEffectiveness *= serpent_summon.MinionShare(Main.player[Projectile.owner].ownedProjectileCounts[Type]);

            // 삼지창 우클릭(채찍)으로 내가 때린 적: 내 소환수 피해 증가
            if (Projectile.owner == Main.myPlayer && QuenchMarkNPC.WhipMarked(target))
                modifiers.SourceDamage *= 1f + fisola.Content.Projectiles.SerpentAlt.WhipTagBonus;
        }

        // 맥동의 진주: 소환수 적중도 검기 적중 횟수에 포함
        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (Projectile.owner == Main.myPlayer)
                Main.LocalPlayer.GetModPlayer<PearlPlayer>().RegisterSlashHit();
        }
    }
}
