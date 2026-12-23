using fisola.Content.Locale;
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using fisola.Content.Dialogue;
using fisola.Items;
using fisola.Content.Gauge;
using fisola.Content.Quest;
using fisola.Content.Projectiles;

namespace fisola.Content.Skill
{
    public class SerpentSkillPlayer : ModPlayer
    {
        // ===== 조정하기 쉬운 숫자들 =====
        public const int UnlockLevel = 8;     // 해금 레벨
        public const int WaveTicks = 120;     // 물방울 띠가 화면을 지나가는 시간 (60 = 1초, 120 = 2초)
        public const int FilterTicks = 600;   // 푸른 필터 지속시간 (10초)
        const bool LockControlsWhileCasting = false; // true면 물방울이 지나가는 동안 조작 불가
        const int DamageMultiplier = 100;     // 무기 공격력의 10000% = 100배
        public const int BuffTicks = 600;              // 공격력 증가 지속시간 (10초)
        public const int BoostedBuffTicks = 900;       // 패시브 [황산 군주의 격노]를 얻은 뒤 (15초)
        public const float BuffDamage = 0.5f;          // 공격력 증가율 (+50%)
        public const float BoostedBuffDamage = 0.75f;  // 패시브를 얻은 뒤 (+75%)
        const int EnergyCost = EnergyPlayer.MaxEnergy;
        const int CooldownTicks = 0;          // 재사용 대기시간. 제한 없애려면 0

        public int CastTimer;    // 0보다 크면 물방울 이펙트 진행 중
        public int FilterTimer;  // 0보다 크면 푸른 필터 표시 중
        public int Cooldown;

        public bool Casting => CastTimer > 0;

        // 스킬 키를 눌렀을 때 (내 캐릭터에서만 호출됨)
        public override void ProcessTriggers(TriggersSet triggersSet)
        {
            if (SerpentSkillSystem.SkillKey != null && SerpentSkillSystem.SkillKey.JustPressed)
                TryCast();
        }

        void TryCast()
        {
            if (Casting || Player.dead || DialogueManager.Active)
                return;

            if (Player.GetModPlayer<SerpentPlayer>().Level < UnlockLevel)
            {
                FText.Chat(L.F("msg.skillLocked", UnlockLevel), Color.Gray);
                return;
            }

            if (Cooldown > 0)
            {
                FText.Chat(L.F("msg.cooldown", Cooldown / 60 + 1), Color.Gray);
                return;
            }

            if (FindSerpent() == null)
                return;

            // 게이지 4칸이 모두 차 있어야 하고, 사용하면 전부 소모
            EnergyPlayer energy = Player.GetModPlayer<EnergyPlayer>();
            if (!energy.Has(EnergyCost))
            {
                FText.Chat(L.F("msg.noEnergy", energy.Energy, EnergyCost), Color.Gray);
                return;
            }
            energy.SpendAll();

            CastTimer = WaveTicks;
            FilterTimer = FilterTicks;
            mascot.Play(Player, mascot.ActionSing);
            Main.playerInventory = false;
        }

        // 컷신 중에는 모든 조작 막기
        public override void SetControls()
        {
            if (!Casting || !LockControlsWhileCasting)
                return;

            Player.controlLeft = false;
            Player.controlRight = false;
            Player.controlUp = false;
            Player.controlDown = false;
            Player.controlJump = false;
            Player.controlUseItem = false;
            Player.controlUseTile = false;
            Player.controlThrow = false;
        }

        // 컷신 중 무적
        public override bool ImmuneTo(PlayerDeathReason damageSource, int cooldownCounter, bool dodgeable)
        {
            return Casting;
        }

        public override void PostUpdate()
        {
            if (Player.whoAmI != Main.myPlayer)
                return;

            if (Cooldown > 0)
                Cooldown--;

            if (Player.dead)
            {
                CastTimer = 0;
                FilterTimer = 0;
                return;
            }

            if (FilterTimer > 0)
                FilterTimer--;

            if (!Casting)
                return;

            // 물방울이 지나가는 동안 무적
            Player.immune = true;
            Player.immuneTime = Math.Max(Player.immuneTime, 2);

            CastTimer--;
            if (CastTimer == 0)
                Strike();
        }

        // 컷신이 끝나는 순간: 화면 안의 모든 적에게 대미지 + 공격력 버프
        void Strike()
        {
            Cooldown = CooldownTicks;

            Item weapon = FindSerpent();
            if (weapon == null)
                return;

            // 버프를 걸기 전의 공격력 기준으로 계산
            long total = (long)Player.GetWeaponDamage(weapon) * DamageMultiplier;
            int damage = (int)Math.Min(total, int.MaxValue / 2);

            Rectangle screen = new Rectangle((int)Main.screenPosition.X, (int)Main.screenPosition.Y,
                Main.screenWidth, Main.screenHeight);

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.townNPC || npc.dontTakeDamage || npc.immortal || npc.lifeMax <= 5)
                    continue;
                if (!npc.Hitbox.Intersects(screen))
                    continue;

                int dir = npc.Center.X >= Player.Center.X ? 1 : -1;
                Player.ApplyDamageToNPC(npc, damage, 0f, dir, false, DamageClass.Melee, false);
            }

            bool boosted = Player.GetModPlayer<QuestPlayer>().IsDone(QuestLine.OldDuke);
            Player.AddBuff(ModContent.BuffType<SerpentSurgeBuff>(), boosted ? BoostedBuffTicks : BuffTicks);
            SoundEngine.PlaySound(SoundID.Item74, Player.Center);
        }

        // 들고 있는 serpent, 없으면 인벤토리의 serpent
        Item FindSerpent() => SerpentForm.Find(Player);
    }
}