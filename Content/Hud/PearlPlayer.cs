using fisola.Content.Locale;
using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using fisola.Content.Net;

namespace fisola.Content.Hud
{
    // 진주의 해금 / 장착 상태, 해금 조건 추적, 그리고 효과 적용을 담당합니다
    public class PearlPlayer : ModPlayer
    {
        // 제작 여부를 추적할 아이템들 (해금 조건에 쓰이는 것만 기록)
        static readonly int[] TrackedCrafts =
        {
            ItemID.TerrasparkBoots,
            ItemID.AnkhShield,
            ItemID.TurtleHelmet,
            ItemID.TurtleScaleMail,
            ItemID.TurtleLeggings,
        };

        private readonly bool[] unlocked = new bool[PearlTable.Count];
        private readonly int[] equipped = { -1, -1 };               // [위쪽 소켓, 아래쪽 소켓] 장착된 진주 번호 (-1 = 비어 있음)

        private readonly HashSet<string> meleeObtained = new HashSet<string>();
        private readonly HashSet<int> crafted = new HashSet<int>();
        public long ArmsDealerSpent;     // 총포상에게 쓴 돈 (구리 단위)
        public double WorldTicks;        // 세계에서 보낸 시간 (게임 내 틱)
        public bool VisitedOcean;

        private int slashHits;
        private long lastCoins = -1;

        // ===== 조회 =====
        public bool IsUnlocked(int index) => index >= 0 && index < unlocked.Length && unlocked[index];
        public int Equipped(int socket) => equipped[socket];
        public int MeleeObtainedCount => meleeObtained.Count;
        public float DaysSpent => (float)(WorldTicks / 86400.0); // 낮 54000 + 밤 32400 = 하루
        public bool HasCrafted(int itemType) => crafted.Contains(itemType);

        // 보스를 잡았는지 (해금 조건). 멀티: 내가 때려 잡은 기록만 / 싱글: 월드에서 잡혔으면 인정
        public bool Beat(string key, bool worldDowned) =>
            Player.GetModPlayer<SerpentPlayer>().Has(key) || (worldDowned && Main.netMode == NetmodeID.SinglePlayer);

        public bool HasEffect(PearlEffect effect)
        {
            for (int s = 0; s < equipped.Length; s++)
            {
                if (equipped[s] >= 0 && (PearlTable.All[equipped[s]].Effects & effect) != 0)
                    return true;
            }
            return false;
        }

        // 시간의 진주: 게이지 충전 시간 배율 (EnergyPlayer에서 사용)
        public float EnergyChargeMultiplier => HasEffect(PearlEffect.Time) ? PearlTable.TimeChargeMult : 1f;

        // ===== 장착 / 해제 =====
        public bool TryEquip(int pearlIndex)
        {
            if (!IsUnlocked(pearlIndex))
                return false;
            equipped[PearlTable.SocketOf(pearlIndex)] = pearlIndex;
            return true;
        }

        public void Unequip(int socket)
        {
            equipped[socket] = -1;
        }

        // ===== 멀티플레이: 장착한 진주를 서버와 다른 사람에게 알림 =====
        // 아이템 드롭의 행운은 서버가 계산하므로, 서버가 몰라서는 [발견의 진주]가 효과를 내지 못합니다.
        public override void SyncPlayer(int toWho, int fromWho, bool newPlayer)
        {
            ModPacket p = FisolaNet.Packet(FisolaNet.PearlSync);
            p.Write((byte)Player.whoAmI);
            p.Write((sbyte)equipped[0]);
            p.Write((sbyte)equipped[1]);
            p.Send(toWho, fromWho);
        }

        public override void CopyClientState(ModPlayer targetCopy)
        {
            var t = (PearlPlayer)targetCopy;
            t.equipped[0] = equipped[0];
            t.equipped[1] = equipped[1];
        }

        public override void SendClientChanges(ModPlayer clientPlayer)
        {
            var old = (PearlPlayer)clientPlayer;
            if (old.equipped[0] != equipped[0] || old.equipped[1] != equipped[1])
                SyncPlayer(-1, Main.myPlayer, false);
        }

        public static void HandlePacket(BinaryReader reader, int whoAmI)
        {
            int index = reader.ReadByte();
            int top = reader.ReadSByte(), bottom = reader.ReadSByte();
            if (Main.netMode == NetmodeID.Server)
                index = whoAmI;   // 보낸 사람 자신의 값만 받음
            else if (index == Main.myPlayer)
                return;
            if (index < 0 || index >= Main.maxPlayers)
                return;

            PearlPlayer pp = Main.player[index].GetModPlayer<PearlPlayer>();
            pp.equipped[0] = Math.Clamp(top, -1, PearlTable.Count - 1);
            pp.equipped[1] = Math.Clamp(bottom, -1, PearlTable.Count - 1);
            if (Main.netMode == NetmodeID.Server)
                pp.SyncPlayer(-1, whoAmI, false);   // 다른 사람들에게 전달
        }

        // ===== 제작 기록 (PearlCraftTracker에서 호출) =====
        public void OnCrafted(int itemType)
        {
            if (Array.IndexOf(TrackedCrafts, itemType) >= 0)
                crafted.Add(itemType);
        }

        // ===== 검기 적중 기록 (PearlProjectile에서 호출) =====
        public void RegisterSlashHit()
        {
            if (!HasEffect(PearlEffect.Pulse))
            {
                slashHits = 0;
                return;
            }

            slashHits++;
            if (slashHits >= PearlTable.PulseHitsRequired)
            {
                slashHits = 0;
                Player.AddBuff(ModContent.BuffType<PulseBuff>(), PearlTable.PulseBuffTicks);
            }
        }

        public override void OnEnterWorld()
        {
            slashHits = 0;
            lastCoins = -1;
        }

        // ===== 해금 조건 추적 =====
        public override void PostUpdate()
        {
            if (Player.whoAmI != Main.myPlayer)
                return;

            WorldTicks += Main.dayRate;

            if (Player.ZoneBeach)
                VisitedOcean = true;

            TrackArmsDealerSpending();

            if (Main.GameUpdateCount % 30 == 0)
            {
                ScanMeleeWeapons();
                CheckUnlocks();
            }
        }

        // 총포상 상점이 열려 있는 동안 줄어든 돈을 '사용한 금액'으로 기록
        private void TrackArmsDealerSpending()
        {
            bool inArmsShop = Main.npcShop != 0
                && Player.talkNPC >= 0
                && Main.npc[Player.talkNPC].type == NPCID.ArmsDealer;

            if (!inArmsShop)
            {
                lastCoins = -1;
                return;
            }

            long coins = CountAllCoins();
            if (lastCoins >= 0 && coins < lastCoins)
                ArmsDealerSpent += lastCoins - coins;
            lastCoins = coins;
        }

        private long CountAllCoins()
        {
            bool overflow;
            long total = Utils.CoinsCount(out overflow, Player.inventory);
            total += Utils.CoinsCount(out overflow, Player.bank.item);
            total += Utils.CoinsCount(out overflow, Player.bank2.item);
            total += Utils.CoinsCount(out overflow, Player.bank3.item);
            total += Utils.CoinsCount(out overflow, Player.bank4.item);
            return total;
        }

        // 인벤토리에 들어온 근거리 무기의 '종류'를 기록
        private void ScanMeleeWeapons()
        {
            if (meleeObtained.Count >= PearlTable.MeleeRequired && unlocked[0])
                return;

            foreach (Item item in Player.inventory)
            {
                if (item.IsAir || item.damage <= 0 || item.useStyle <= 0)
                    continue;
                if (!item.CountsAsClass(DamageClass.Melee))
                    continue;
                if (item.pick > 0 || item.axe > 0 || item.hammer > 0 || item.accessory || item.ammo != AmmoID.None)
                    continue;

                meleeObtained.Add(ItemID.Search.GetName(item.type));
            }
        }

        private void CheckUnlocks()
        {
            for (int i = 0; i < unlocked.Length; i++)
            {
                if (unlocked[i])
                    continue;
                if (!PearlTable.All[i].IsMet(this))
                    continue;

                unlocked[i] = true;
                FText.Chat(L.F("msg.pearlUnlocked", PearlTable.All[i].Name), Color.Gold);
            }
        }

        // ===== 효과 적용 =====
        public override void PostUpdateEquips()
        {
            if (HasEffect(PearlEffect.Giant))
            {
                Player.GetDamage(DamageClass.Generic) += PearlTable.GiantDamage;
                Player.GetAttackSpeed(DamageClass.Generic) += PearlTable.GiantAttackSpeed;
            }

            if (HasEffect(PearlEffect.Swift))
            {
                Player.moveSpeed += PearlTable.SwiftMoveSpeed;
                Player.GetAttackSpeed(DamageClass.Generic) += PearlTable.SwiftAttackSpeed;
            }

            if (HasEffect(PearlEffect.Defense))
                Player.statDefense += PearlTable.DefenseBonus;
        }

        public override void UpdateLifeRegen()
        {
            if (HasEffect(PearlEffect.Regen))
                Player.lifeRegen += PearlTable.RegenBonus;

            if (Player.HasBuff<PulseBuff>())
                Player.lifeRegen += PearlTable.PulseRegen;
        }

        public override void GetHealLife(Item item, bool quickHeal, ref int healValue)
        {
            if (Player.HasBuff<PulseBuff>())
                healValue = (int)(healValue * PearlTable.PulseHealMult);
        }

        public override void ModifyLuck(ref float luck)
        {
            if (HasEffect(PearlEffect.Discovery))
                luck += PearlTable.DiscoveryLuck;
        }

        // 저항의 진주: 디버프 시간이 매 틱 한 번 더 줄어들어 지속시간이 절반이 됨
        public override void PostUpdateMiscEffects()
        {
            if (Player.whoAmI != Main.myPlayer || !HasEffect(PearlEffect.Resistance))
                return;

            for (int i = 0; i < Player.buffType.Length; i++)
            {
                int type = Player.buffType[i];
                if (type <= 0 || !Main.debuff[type] || Main.buffNoTimeDisplay[type])
                    continue;
                if (Player.buffTime[i] > 2)
                    Player.buffTime[i]--;
            }
        }

        // ===== 저장 / 불러오기 =====
        public override void SaveData(TagCompound tag)
        {
            var keys = new List<string>();
            for (int i = 0; i < unlocked.Length; i++)
            {
                if (unlocked[i])
                    keys.Add(PearlTable.All[i].Key);
            }
            tag["pearlUnlocked"] = keys;
            tag["pearlEquipped"] = new List<int>(equipped);
            tag["pearlMelee"] = new List<string>(meleeObtained);
            tag["pearlCrafted"] = new List<int>(crafted);
            tag["pearlArmsSpent"] = ArmsDealerSpent;
            tag["pearlWorldTicks"] = WorldTicks;
            tag["pearlOcean"] = VisitedOcean;
        }

        public override void LoadData(TagCompound tag)
        {
            Array.Clear(unlocked, 0, unlocked.Length);
            equipped[0] = equipped[1] = -1;
            meleeObtained.Clear();
            crafted.Clear();

            foreach (string key in tag.GetList<string>("pearlUnlocked"))
            {
                int index = Array.FindIndex(PearlTable.All, p => p.Key == key);
                if (index >= 0)
                    unlocked[index] = true;
            }

            IList<int> equip = tag.GetList<int>("pearlEquipped");
            for (int s = 0; s < equipped.Length && s < equip.Count; s++)
            {
                int index = equip[s];
                if (index >= 0 && index < unlocked.Length && unlocked[index] && PearlTable.SocketOf(index) == s)
                    equipped[s] = index;
            }

            foreach (string name in tag.GetList<string>("pearlMelee"))
                meleeObtained.Add(name);
            foreach (int type in tag.GetList<int>("pearlCrafted"))
                crafted.Add(type);

            ArmsDealerSpent = tag.GetLong("pearlArmsSpent");
            WorldTicks = tag.GetDouble("pearlWorldTicks");
            VisitedOcean = tag.GetBool("pearlOcean");
        }
    }
}
