using fisola.Content.Locale;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameInput;
using Terraria.ModLoader;
using fisola.Content.Dialogue;
using fisola.Content.Gauge;
using fisola.Items;
using fisola.Content.Quest;
using fisola.Content.Projectiles;

namespace fisola.Content.Skill
{
    public class DashKeybindSystem : ModSystem
    {
        public static ModKeybind DashKey;

        public override void Load()
        {
            DashKey = KeybindLoader.RegisterKeybind(Mod, "SerpentDash", "F"); // 기본 키: F (설정에서 변경 가능)
        }

        public override void Unload()
        {
            DashKey = null;
        }
    }

    public class DashPlayer : ModPlayer
    {
        // ===== 조정하기 쉬운 숫자들 =====
        public const int UnlockLevel = 3;   // 해금 레벨
        public const int EnergyCost = 1;    // 필요한 게이지 칸 수
        public const int DashTicks = 12;    // 돌진 시간 (60 = 1초)
        const float DashSpeed = 24f;        // 돌진 속도 (DashTicks x DashSpeed = 이동 거리, 약 288픽셀 = 18칸)
        const float EndSpeedMul = 0.35f;    // 돌진이 끝날 때 남기는 속도 비율 (너무 멀리 튕겨 나가지 않게)

        // [추가] 대미지와 무적
        const float DashDamageMultiplier = 3f; // 돌진 대미지 = 무기 공격력 x 3 (300%)
        const float DashKnockback = 6f;        // 돌진에 맞은 적이 밀려나는 힘
        const int DashHitPadding = 10;         // 돌진 판정을 캐릭터 몸보다 사방으로 넓히는 크기 (픽셀)
        const int ImmuneExtraTicks = 6;        // 돌진이 끝난 뒤에도 무적이 이어지는 시간 (60 = 1초)
        public const float BoostedDamageMultiplier = 4.5f; // 돌진 대미지 배율 (기본 3)
        const float BoostedSpeed = 30f;                    // 돌진 속도 (기본 24)
        const int BoostedImmuneExtraTicks = 18;            // 돌진 후 무적 연장 (기본 6)

        public int DashTimer;
        Vector2 dashDir;

        int dashDamage;                                   // [추가] 이번 돌진의 대미지
        int immuneTimer;                                  // [추가] 0보다 크면 무적
        float dashSpeed;                                  // 이번 돌진의 속도
        readonly HashSet<int> hitNpcs = new HashSet<int>(); // [추가] 이번 돌진에서 이미 맞힌 적 (적당 한 번만)

        public bool Dashing => DashTimer > 0;

        // 효과 배치: (돌진 방향 기준 앞뒤 거리, 좌우 거리, 기울기) x dash_01 ~ dash_09
        static readonly float[,] BurstLayout =
        {
            { -20f, -34f,  0.10f },
            { -50f,  30f, -0.12f },
            { -80f, -10f,  0.05f },
            { -10f,  46f, -0.20f },
            { -110f, 38f,  0.15f },
            { -60f, -52f,  0.18f },
            { -140f, -30f, -0.08f },
            { -95f,  10f,  0.00f },
            { -170f, 20f,  0.12f },
        };

        public override void ProcessTriggers(TriggersSet triggersSet)
        {
            if (DashKeybindSystem.DashKey != null && DashKeybindSystem.DashKey.JustPressed)
                TryDash();
        }

        void TryDash()
        {
            if (Dashing || Player.dead || DialogueManager.Active)
                return;
            if (Player.GetModPlayer<SerpentSkillPlayer>().Casting)
                return;

            if (Player.GetModPlayer<SerpentPlayer>().Level < UnlockLevel)
            {
                FText.Chat(L.F("msg.dashLocked", UnlockLevel), Color.Gray);
                return;
            }

            Item weapon = FindSerpent();
            if (weapon == null)
                return;

            EnergyPlayer energy = Player.GetModPlayer<EnergyPlayer>();
            if (!energy.Has(EnergyCost))
            {
                FText.Chat(L.F("msg.noEnergy", energy.Energy, EnergyCost), Color.Gray);
                return;
            }
            energy.TrySpend(EnergyCost);

            // 마우스 방향으로 돌진 (마우스가 캐릭터 위에 있으면 보고 있는 방향)
            dashDir = (Main.MouseWorld - Player.Center).SafeNormalize(new Vector2(Player.direction, 0f));
            DashTimer = DashTicks;

            // [추가] 무기 공격력(레벨, 버프 반영) 기준으로 대미지를 정하고, 무적 시작
            bool boosted = Player.GetModPlayer<QuestPlayer>().IsDone(QuestLine.Fishron);
            dashSpeed = boosted ? BoostedSpeed : DashSpeed;
            dashDamage = (int)(Player.GetWeaponDamage(weapon) * (boosted ? BoostedDamageMultiplier : DashDamageMultiplier));
            immuneTimer = DashTicks + (boosted ? BoostedImmuneExtraTicks : ImmuneExtraTicks);
            hitNpcs.Clear();

            SpawnEffects();
            mascot.Play(Player, mascot.ActionSpin);
        }

        void SpawnEffects()
        {
            int type = ModContent.ProjectileType<DashEffect>();
            var source = Player.GetSource_Misc("SerpentDash");
            float angle = dashDir.ToRotation();
            Vector2 side = dashDir.RotatedBy(MathHelper.PiOver2);

            // 가장 큰 파동: 돌진하는 동안 캐릭터를 따라다님 (ai0 = 0)
            Projectile.NewProjectile(source, Player.Center, Vector2.Zero, type, 0, 0f, Player.whoAmI, 0f, angle);

            // 나머지 효과: 출발 지점에서 한꺼번에 나왔다 사라짐 (ai0 = 1~9)
            for (int i = 0; i < 9; i++)
            {
                Vector2 pos = Player.Center + dashDir * BurstLayout[i, 0] + side * BurstLayout[i, 1];
                Projectile.NewProjectile(source, pos, Vector2.Zero, type, 0, 0f, Player.whoAmI, i + 1, angle + BurstLayout[i, 2]);
            }

            // 거품과 반짝이 (ai0 = 10): 위로 떠오르며 사라짐
            Projectile.NewProjectile(source, Player.Center, new Vector2(0f, -1.2f), type, 0, 0f, Player.whoAmI, 10f, 0f);
        }

        public override void PreUpdateMovement()
        {
            if (!Dashing)
                return;

            if (Player.dead)
            {
                DashTimer = 0;
                immuneTimer = 0;
                return;
            }

            Player.velocity = dashDir * dashSpeed;
            Player.direction = dashDir.X >= 0f ? 1 : -1;
            Player.fallStart = (int)(Player.position.Y / 16f); // 돌진 직후 낙하 피해 방지

            // [추가] 이번 틱에 지나갈 경로 전체를 판정 (속도가 빨라서 얇은 적을 건너뛰지 않도록)
            if (Player.whoAmI == Main.myPlayer)
                HitEnemies();

            DashTimer--;
            if (DashTimer == 0)
                Player.velocity *= EndSpeedMul;
        }

        // [추가] 돌진 경로에 닿은 적에게 대미지 (적당 한 번)
        void HitEnemies()
        {
            Rectangle now = Player.Hitbox;
            Rectangle next = now;
            next.Offset((int)Player.velocity.X, (int)Player.velocity.Y);
            Rectangle sweep = Rectangle.Union(now, next);
            sweep.Inflate(DashHitPadding, DashHitPadding);

            int dir = dashDir.X >= 0f ? 1 : -1;

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.townNPC || npc.dontTakeDamage || npc.immortal || npc.lifeMax <= 5)
                    continue;
                if (hitNpcs.Contains(i) || !npc.Hitbox.Intersects(sweep))
                    continue;

                hitNpcs.Add(i);
                Player.ApplyDamageToNPC(npc, dashDamage, DashKnockback, dir, false, DamageClass.Melee, false);
            }
        }

        // [추가] 돌진 중(과 직후 잠깐) 무적
        public override bool ImmuneTo(PlayerDeathReason damageSource, int cooldownCounter, bool dodgeable)
        {
            return immuneTimer > 0;
        }

        // [추가] 무적 시간 줄이기
        public override void PostUpdate()
        {
            if (Player.whoAmI != Main.myPlayer)
                return;

            if (Player.dead)
            {
                immuneTimer = 0;
                return;
            }

            if (immuneTimer > 0)
                immuneTimer--;
        }

        // 들고 있는 serpent, 없으면 인벤토리의 serpent
        Item FindSerpent() => SerpentForm.Find(Player);
    }
}