using System.Collections.Generic;
using System.IO;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace fisola.Content.Net
{
    // ================================================================
    //  멀티플레이 메시지 번호 (첫 바이트). 모든 메시지는 FisolaMod.HandlePacket에서 여기로 나뉩니다.
    //  10: 보스 처치 기록 / 11: 플레이어의 결말 선택 / 12: 할루시네이션 바이옴이 생겼다는 알림 / 13: 장착한 진주 / 14: 우로보로스를 불러 달라는 부탁 / 15: 정보의 바다 보스를 불러 달라는 부탁 / 16: 정보석이 생겼다는 알림
    //  (0~2는 예전에 바이옴을 지우고 되살리던 번호. 멀티에서는 바이옴이 사라지지 않으므로 없앴습니다)
    // ================================================================
    public static class FisolaNet
    {
        public const byte BossDefeated = 10;
        public const byte PlayerChoice = 11;
        public const byte HalluSpawned = 12;
        public const byte PearlSync = 13;
        public const byte CallOuroboros = 14;
        public const byte CallSeaBoss = 15;
        public const byte PathOpened = 16;

        public static ModPacket Packet(byte type)
        {
            ModPacket p = ModContent.GetInstance<FisolaMod>().GetPacket();
            p.Write(type);
            return p;
        }

        public static void Handle(BinaryReader reader, int whoAmI)
        {
            byte type = reader.ReadByte();
            switch (type)
            {
                case BossDefeated:
                    SerpentBossTracker.HandlePacket(reader);
                    break;
                case PlayerChoice:
                    Hallucination.Restore.HaluChoicePlayer.HandlePacket(reader, whoAmI);
                    break;
                case HalluSpawned:
                    if (Main.netMode == NetmodeID.MultiplayerClient)
                        Hallucination.HalluWorld.AnnounceSpawn();
                    break;
                case PathOpened:
                    if (Main.netMode == NetmodeID.MultiplayerClient)
                        Hallucination.Ouro.InfoStoneWorld.Announce();
                    break;
                case PearlSync:
                    Hud.PearlPlayer.HandlePacket(reader, whoAmI);
                    break;
                case CallOuroboros:
                    bool first = reader.ReadBoolean();
                    if (Main.netMode == NetmodeID.Server)
                        Hallucination.Ouro.Ouroboros.Summon(Main.player[whoAmI], first);
                    break;
                case CallSeaBoss:
                    bool altlinde = reader.ReadBoolean();
                    Microsoft.Xna.Framework.Vector2 from = reader.ReadVector2();
                    if (Main.netMode == NetmodeID.Server)
                        Hallucination.Sea.SeaBoss.Summon(Main.player[whoAmI], altlinde, from);
                    break;
            }
        }
    }

    // ================================================================
    //  보스 처치 인정 대상: 그 보스가 쓰러지기 전에 한 번이라도 때린 플레이어
    //   - 바닐라가 기록하는 npc.playerInteraction(때린 플레이어 표시)을 사용
    //   - 쌍둥이·세상을 먹는 자처럼 몸이 여럿이면, 먼저 쓰러진 몸에서 때린 기록도 모아 둠
    //   - 골렘·문로드처럼 부위가 따로 있으면, 쓰러지는 순간 남아 있는 부위의 기록도 합침
    //   - 칼라미티 보스가 부리는 부위(끝없는 공허의 어둠 에너지 등)를 때린 것도 인정
    //   - 보스를 놓치고 싸움이 끝나면 모아 둔 기록을 비움 (다음 도전에 섞이지 않게)
    //   - 게임을 나간 사람의 기록은 지움 (그 자리에 새로 들어온 사람이 대신 인정받지 않게)
    //  서버 / 싱글에서만 사용
    // ================================================================
    public static class BossCredit
    {
        static readonly Dictionary<string, bool[]> pending = new Dictionary<string, bool[]>();

        // 칼라미티: 따로 움직이는 부위의 NPC 이름 → 주인 보스의 NPC 이름
        static readonly Dictionary<string, string> PartOwner = new Dictionary<string, string>
        {
            ["ProfanedGuardianDefender"] = "ProfanedGuardianCommander",
            ["ProfanedGuardianHealer"] = "ProfanedGuardianCommander",
            ["DarkEnergy"] = "CeaselessVoid",
            ["PolterPhantom"] = "Polterghast",
            ["AnahitasIceShield"] = "Anahita",
        };
        static readonly Dictionary<string, bool[]> partHits = new Dictionary<string, bool[]>();   // 주인 보스 이름 → 먼저 쓰러진 부위를 때린 기록

        public static void Clear()
        {
            pending.Clear();
            partHits.Clear();
        }

        static string OwnerOf(NPC npc) =>
            npc.ModNPC != null && npc.ModNPC.Mod.Name == SerpentProgress.CalamityModName
            && PartOwner.TryGetValue(npc.ModNPC.Name, out string owner) ? owner : null;

        // 부위가 먼저 쓰러졌을 때 (SerpentBossTracker가 모든 NPC에 대해 부름)
        public static void RememberPart(NPC npc)
        {
            string owner = OwnerOf(npc);
            if (owner == null)
                return;
            if (!partHits.TryGetValue(owner, out bool[] arr))
                partHits[owner] = arr = new bool[Main.maxPlayers];
            Or(arr, npc);
        }

        // 이 보스의 부위를 때린 기록을 합침 (먼저 쓰러진 부위 + 남아 있는 부위)
        static void AddParts(bool[] dst, NPC npc)
        {
            if (npc.ModNPC == null || npc.ModNPC.Mod.Name != SerpentProgress.CalamityModName)
                return;
            string name = npc.ModNPC.Name;
            if (partHits.TryGetValue(name, out bool[] arr))
                Or(dst, arr);
            for (int i = 0; i < Main.maxNPCs; i++)
                if (Main.npc[i].active && OwnerOf(Main.npc[i]) == name)
                    Or(dst, Main.npc[i]);
        }

        // 게임을 나간 플레이어의 자리 번호에 남은 기록을 지움
        public static void ForgetPlayer(int player)
        {
            foreach (bool[] arr in pending.Values)
                arr[player] = false;
            foreach (bool[] arr in partHits.Values)
                arr[player] = false;
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC n = Main.npc[i];
                if (!n.active)
                    continue;
                n.playerInteraction[player] = false;
                if (n.lastInteraction == player)
                    n.lastInteraction = 255;   // 이 값이 남으면 새로 온 사람의 첫 타격이 기록되지 않음
            }
            CalamityBossWatcher.ForgetPlayer(player);
        }

        // 몸 하나가 쓰러졌을 때: 그 몸을 때린 기록을 모아 둠
        public static void Merge(string group, NPC npc)
        {
            if (!pending.TryGetValue(group, out bool[] arr))
                pending[group] = arr = new bool[Main.maxPlayers];
            Or(arr, npc);
            AddParts(arr, npc);
        }

        // 보스가 완전히 쓰러졌을 때: 인정할 플레이어 목록 (모아 둔 기록 + 이 NPC + 남아 있는 같은 보스의 부위)
        public static bool[] Collect(string group, NPC npc, int[] partTypes)
        {
            var result = new bool[Main.maxPlayers];
            if (pending.TryGetValue(group, out bool[] arr))
                Or(result, arr);
            pending.Remove(group);
            Or(result, npc);
            AddParts(result, npc);
            if (partTypes != null)
                for (int i = 0; i < Main.maxNPCs; i++)
                {
                    NPC o = Main.npc[i];
                    if (o.active && System.Array.IndexOf(partTypes, o.type) >= 0)
                        Or(result, o);
                }
            return result;
        }

        public static bool AnyOf(bool[] who)
        {
            if (who == null)
                return false;
            for (int i = 0; i < who.Length; i++)
                if (who[i] && Main.player[i].active)
                    return true;
            return false;
        }

        static void Or(bool[] dst, NPC npc)
        {
            for (int i = 0; i < Main.maxPlayers; i++)
                if (npc.playerInteraction[i])
                    dst[i] = true;
        }

        static void Or(bool[] dst, bool[] src)
        {
            for (int i = 0; i < dst.Length && i < src.Length; i++)
                if (src[i])
                    dst[i] = true;
        }
    }

    public class BossCreditSystem : ModSystem
    {
        const int IdleTicks = 600;   // 보스가 하나도 없는 채로 이만큼 지나면 모아 둔 기록을 비움 (60 = 1초)

        readonly bool[] wasActive = new bool[Main.maxPlayers];
        int idle;

        public override void OnWorldLoad() => Reset();
        public override void OnWorldUnload() => Reset();

        void Reset()
        {
            BossCredit.Clear();
            System.Array.Clear(wasActive, 0, wasActive.Length);
            idle = 0;
        }

        public override void PreUpdateNPCs()
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            for (int i = 0; i < Main.maxPlayers; i++)
            {
                bool now = Main.player[i].active;
                if (wasActive[i] && !now)
                    BossCredit.ForgetPlayer(i);
                wasActive[i] = now;
            }

            if (AnyBoss())
                idle = 0;
            else if (idle < IdleTicks && ++idle == IdleTicks)
                BossCredit.Clear();
        }

        static bool AnyBoss()
        {
            foreach (NPC n in Main.ActiveNPCs)
                if (n.boss || NPCID.Sets.ShouldBeCountedAsBoss[n.type]
                    || n.type == NPCID.EaterofWorldsHead || n.type == NPCID.EaterofWorldsBody || n.type == NPCID.EaterofWorldsTail)
                    return true;
            return false;
        }
    }
}
