using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using fisola.Content.Projectiles;

namespace fisola.Content.Hud
{
    // 검기(small_slash, big_slash)와 형태 변환 투사체에 진주 효과를 입힙니다: 범위 증가(거대), 유도(적중), 적중 횟수 세기(맥동)
    // 진주 정보는 발사한 본인 클라이언트만 알고 있으므로, 내가 쏜 검기에만 적용합니다.
    public class PearlProjectile : GlobalProjectile
    {
        internal static bool IsSlash(Projectile p) =>
            p.type == ModContent.ProjectileType<small_slash>() ||
            p.type == ModContent.ProjectileType<big_slash>() ||
            p.ModProjectile is SerpentShot;   // 원거리 탄, 마법 구체

        public override void OnSpawn(Projectile projectile, IEntitySource source)
        {
            if (!IsSlash(projectile) || projectile.owner != Main.myPlayer)
                return;

            PearlPlayer pearls = Main.LocalPlayer.GetModPlayer<PearlPlayer>();
            if (pearls.HasEffect(PearlEffect.Giant))
            {
                float m = PearlTable.GiantRangeMult;
                projectile.scale *= m;
                projectile.Resize((int)(projectile.width * m), (int)(projectile.height * m));
            }
        }

        public override void PostAI(Projectile projectile)
        {
            if (!IsSlash(projectile) || projectile.owner != Main.myPlayer)
                return;
            if (!Main.LocalPlayer.GetModPlayer<PearlPlayer>().HasEffect(PearlEffect.Accuracy))
                return;

            // 가장 가까운 적을 찾음
            NPC target = null;
            float best = PearlTable.HomingRange;
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.CanBeChasedBy(projectile))
                    continue;

                float dist = Vector2.Distance(projectile.Center, npc.Center);
                if (dist < best)
                {
                    best = dist;
                    target = npc;
                }
            }
            if (target == null)
                return;

            // 속도는 그대로 두고 방향만 서서히 적 쪽으로 꺾음
            float speed = projectile.velocity.Length();
            if (speed < 0.01f)
                return;

            Vector2 desired = (target.Center - projectile.Center).SafeNormalize(projectile.velocity.SafeNormalize(Vector2.UnitX));
            Vector2 dir = Vector2.Lerp(projectile.velocity / speed, desired, PearlTable.HomingTurn).SafeNormalize(desired);
            projectile.velocity = dir * speed;

            if (projectile.timeLeft % 10 == 0)
                projectile.netUpdate = true;
        }

        public override void OnHitNPC(Projectile projectile, NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (!IsSlash(projectile) || projectile.owner != Main.myPlayer)
                return;

            Main.LocalPlayer.GetModPlayer<PearlPlayer>().RegisterSlashHit();
        }
    }

    // 멀티플레이: 다른 사람이 쏜 검기도 그 사람의 [거대의 진주] 크기대로 보이게 함 (피해 판정은 쏜 사람의 컴퓨터가 함)
    public class PearlRemoteSize : GlobalProjectile
    {
        public override bool InstancePerEntity => true;
        bool done;

        public override bool AppliesToEntity(Projectile entity, bool lateInstantiation) => PearlProjectile.IsSlash(entity);

        public override bool PreAI(Projectile projectile)
        {
            if (done)
                return true;
            done = true;
            if (Main.netMode == NetmodeID.SinglePlayer || projectile.owner == Main.myPlayer
                || projectile.owner < 0 || projectile.owner >= Main.maxPlayers)
                return true;
            if (Main.player[projectile.owner].GetModPlayer<PearlPlayer>().HasEffect(PearlEffect.Giant))
            {
                // 받은 위치는 이미 커진 검기의 왼쪽 위라서, 위치는 그대로 두고 크기만 맞춤
                float m = PearlTable.GiantRangeMult;
                projectile.scale *= m;
                projectile.width = (int)(projectile.width * m);
                projectile.height = (int)(projectile.height * m);
            }
            return true;
        }
    }

    // 제작으로 만들어진 아이템을 기록합니다 (테라스파크 부츠, 앙크 방패, 거북 세트)
    public class PearlCraftTracker : GlobalItem
    {
        public override void OnCreated(Item item, ItemCreationContext context)
        {
            if (!(context is RecipeItemCreationContext))
                return;
            if (Main.netMode == NetmodeID.Server)
                return;

            Main.LocalPlayer.GetModPlayer<PearlPlayer>().OnCrafted(item.type);
        }
    }
}
