using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using fisola.Content.Dialogue;
using fisola.Content.Locale;

namespace fisola.Content.Hallucination
{
    // 할루시네이션 퀘스트 진행(플레이어마다 저장)과 Slop/Singularity 세트 효과
    public class HalluPlayer : ModPlayer
    {
        public const string FirstTalkId = "Halu_First";   // 첫 대화 (끝나면 Slop 지급 + 퀘스트 시작)
        public const string ClearId = "Halu_Clear";       // 퀘스트 완료 대화

        bool craftedHead, craftedBody, craftedLegs;

        public bool Talked => Player.GetModPlayer<DialoguePlayer>().Seen(FirstTalkId);
        public bool Cleared => Player.GetModPlayer<DialoguePlayer>().Seen(ClearId);
        public bool CraftedHead => craftedHead;
        public bool CraftedBody => craftedBody;
        public bool CraftedLegs => craftedLegs;
        public bool AllCrafted => craftedHead && craftedBody && craftedLegs;

        public void MarkCrafted(HalluArmorPiece.Slot part)
        {
            if (!Talked)
                return;   // 퀘스트를 받기 전에 만든 것은 세지 않음
            if (part == HalluArmorPiece.Slot.Head) craftedHead = true;
            else if (part == HalluArmorPiece.Slot.Body) craftedBody = true;
            else craftedLegs = true;
        }

        public override void SaveData(TagCompound tag)
        {
            tag["halluHead"] = craftedHead;
            tag["halluBody"] = craftedBody;
            tag["halluLegs"] = craftedLegs;
        }

        public override void LoadData(TagCompound tag)
        {
            craftedHead = tag.GetBool("halluHead");
            craftedBody = tag.GetBool("halluBody");
            craftedLegs = tag.GetBool("halluLegs");
        }

        // ===== 대화에서 부르는 보상 =====
        public static void GiveSlop(Player p)
        {
            var src = p.GetSource_GiftOrReward();
            p.QuickSpawnItem(src, ModContent.ItemType<SlopHelmet>());
            p.QuickSpawnItem(src, ModContent.ItemType<SlopBreastplate>());
            p.QuickSpawnItem(src, ModContent.ItemType<SlopLeggings>());
            FText.Chat(L.T("msg.gotSlop"), new Color(150, 235, 255));
            FText.Chat(L.T("msg.halluQuestStart"), Color.Gold);
        }

        public static void GiveSummon(Player p)
        {
            p.QuickSpawnItem(p.GetSource_GiftOrReward(), ModContent.ItemType<Boss.SlopSummon>());
            FText.Chat(L.T("msg.gotSummon"), new Color(150, 235, 255));
        }

        public static void RegiveSummon(Player p)
        {
            if (p.GetModPlayer<HalluPlayer>().Cleared && !Restore.RestoreQuest.HaluGoneFor(p)
                && p.GetModPlayer<DialoguePlayer>().Seen("Halu_Gift") && !p.HasItem(ModContent.ItemType<Boss.SlopSummon>()))
                GiveSummon(p);
        }

        public static void AnnounceClear(Player p)
        {
            FText.Chat(L.T("msg.halluQuestDone"), Color.Gold);
            SoundEngine.PlaySound(SoundID.AchievementComplete);
        }

        // ===== 세트 효과 =====
        public int SetTier;            // 0 없음, 1 Slop, 2 Singularity
        int collapseCooldown;

        public override void ResetEffects()
        {
            SetTier = 0;
        }

        enum Role { None, Melee, Ranged, Magic, Summon }

        Role HeldRole()
        {
            Item held = Player.HeldItem;
            if (held == null || held.IsAir || held.damage <= 0)
                return Role.None;
            if (held.DamageType.CountsAsClass(DamageClass.Summon)) return Role.Summon;
            if (held.DamageType.CountsAsClass(DamageClass.Magic)) return Role.Magic;
            if (held.DamageType.CountsAsClass(DamageClass.Ranged)) return Role.Ranged;
            if (held.DamageType.CountsAsClass(DamageClass.Melee)) return Role.Melee;
            return Role.None;
        }

        public override void PostUpdateEquips()
        {
            if (collapseCooldown > 0)
                collapseCooldown--;
            if (SetTier == 0)
                return;

            bool sing = SetTier == 2;
            switch (HeldRole())
            {
                case Role.Melee:
                    Player.GetAttackSpeed(DamageClass.Melee) += (sing ? SingularityStats.MeleeSpeed : SlopStats.MeleeSpeed) / 100f;
                    Player.statDefense += sing ? SingularityStats.MeleeDefense : SlopStats.MeleeDefense;
                    break;
                case Role.Magic:
                    Player.manaCost -= (sing ? SingularityStats.ManaCost : SlopStats.ManaCost) / 100f;
                    break;
                case Role.Summon:
                    Player.maxMinions += sing ? SingularityStats.Minions : SlopStats.Minions;
                    break;
            }
        }

        public override bool CanConsumeAmmo(Item weapon, Item ammo)
        {
            if (SetTier > 0 && weapon.DamageType.CountsAsClass(DamageClass.Ranged))
            {
                int chance = SetTier == 2 ? SingularityStats.AmmoSave : SlopStats.AmmoSave;
                if (Main.rand.Next(100) < chance)
                    return false;
            }
            return true;
        }

        // ---- Singularity: 정보 붕괴 ----
        public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone) => TryCollapse(target, damageDone);
        public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone) => TryCollapse(target, damageDone);

        void TryCollapse(NPC target, int damageDone)
        {
            if (SetTier != 2 || collapseCooldown > 0 || Player.whoAmI != Main.myPlayer || damageDone <= 0)
                return;
            // 새 시대의 친구를 함께 착용하면 더 자주, 더 세게
            bool friend = Player.GetModPlayer<Restore.NewEraFriendPlayer>().WithSingularity;
            int chance = SingularityStats.CollapseChance + (friend ? Restore.NewEraFriendStats.CollapseChance : 0);
            if (Main.rand.Next(100) >= chance)
                return;

            collapseCooldown = SingularityStats.CollapseCooldown;
            int damage = Math.Max(1, damageDone * (SingularityStats.CollapseDamage + (friend ? Restore.NewEraFriendStats.CollapseDamage : 0)) / 100);
            Vector2 center = target.Center;
            bool ouroHit = false;   // 우로보로스는 마디가 많으므로 한 번의 붕괴에 한 마디만 맞음

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC n = Main.npc[i];
                if (!n.active || n.friendly || n.dontTakeDamage || n.immortal || n.lifeMax <= 5)
                    continue;
                if (Vector2.Distance(n.Center, center) > SingularityStats.CollapseRadius + n.width / 2f)
                    continue;
                if (n.ModNPC is Ouro.Ouroboros or Ouro.OuroborosBody)
                {
                    if (ouroHit) continue;
                    ouroHit = true;
                }
                n.SimpleStrikeNPC(damage, n.Center.X < center.X ? -1 : 1, false, 0f, DamageClass.Generic);
            }

            SoundEngine.PlaySound(SoundID.Item94 with { Volume = 0.5f, Pitch = 0.4f }, center);
            Color[] colors = { new Color(255, 138, 42), new Color(47, 224, 192), new Color(255, 95, 208), new Color(111, 168, 255) };
            for (int i = 0; i < 28; i++)
            {
                Vector2 v = Main.rand.NextVector2CircularEdge(1f, 1f) * Main.rand.NextFloat(2f, 6f);
                Dust d = Dust.NewDustPerfect(center, DustID.RainbowMk2, v, 0, colors[i % 4], 1.2f);
                d.noGravity = true;
            }
        }
    }
}
