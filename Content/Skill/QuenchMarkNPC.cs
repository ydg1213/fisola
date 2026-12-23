using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using fisola.Content.Projectiles;

namespace fisola.Content.Skill
{
    // 패시브 [별을 꺼트리는 대양]: 무기 본체에 맞은 적은 일정 시간 동안 검기에 받는 피해가 늘어남
    public class QuenchMarkNPC : GlobalNPC
    {
        // ===== 조정하기 쉬운 숫자들 =====
        public const int MarkTicks = 420;        // 표식 지속 시간 (60 = 1초, 420 = 7초)
        public const float DamageBonus = 0.30f;  // 검기 피해 증가율 (0.30 = +30%)

        public override bool InstancePerEntity => true;

        public int Timer;

        // 채찍 표식: 맞은 적은 잠시 동안 '채찍을 친 사람의' 소환수에게 더 큰 피해를 받음
        //  두 표식 모두 때린 사람의 컴퓨터에만 기록되므로, 다른 플레이어의 공격에는 적용되지 않습니다.
        public int WhipTimer;

        public static void MarkWhip(NPC npc, int ticks) => npc.GetGlobalNPC<QuenchMarkNPC>().WhipTimer = ticks;
        public static bool WhipMarked(NPC npc) => npc.GetGlobalNPC<QuenchMarkNPC>().WhipTimer > 0;

        public static void Mark(NPC npc)
        {
            npc.GetGlobalNPC<QuenchMarkNPC>().Timer = MarkTicks; // 다시 맞으면 7초로 갱신
        }

        public override void PostAI(NPC npc)
        {
            if (WhipTimer > 0)
                WhipTimer--;

            if (Timer <= 0)
                return;

            Timer--;

            // 표식이 걸린 동안 푸른 기포가 피어오름
            if (Main.netMode != NetmodeID.Server && Main.GameUpdateCount % 8 == 0)
            {
                Dust d = Dust.NewDustDirect(npc.position, npc.width, npc.height, DustID.BlueTorch, 0f, -1.5f, 100, default, 1.1f);
                d.noGravity = true;
            }
        }

        // 검기(작은/큰)에만 적용. 본체와 돌진, 스킬 대미지는 그대로
        public override void ModifyHitByProjectile(NPC npc, Projectile projectile, ref NPC.HitModifiers modifiers)
        {
            if (Timer <= 0)
                return;

            if (projectile.type == ModContent.ProjectileType<small_slash>()
                || projectile.type == ModContent.ProjectileType<big_slash>())
            {
                modifiers.FinalDamage *= 1f + DamageBonus;
            }
        }
    }
}