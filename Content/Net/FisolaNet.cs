using System.Collections.Generic;
using System.IO;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace fisola.Content.Net
{
    // ================================================================
    //  멀티플레이 메시지 번호 (첫 바이트). 모든 메시지는 FisolaMod.HandlePacket에서 여기로 나뉩니다.
    //  0~2: 할루시네이션 결말 (HalluEnding) / 10: 보스 처치 기록 / 11: 플레이어의 결말 선택 동기화
    // ================================================================
    public static class FisolaNet
    {
        public const byte HalluErase = 0, HalluChoice = 1, HalluRestore = 2;
        public const byte BossDefeated = 10;
        public const byte PlayerChoice = 11;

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
                default:
                    Hallucination.HalluEnding.HandlePacket(type, reader, whoAmI);
                    break;
            }
        }
    }

    // ================================================================
    //  보스 처치 인정 대상: 그 보스가 쓰러지기 전에 한 번이라도 때린 플레이어
    //   - 바닐라가 기록하는 npc.playerInteraction(때린 플레이어 표시)을 사용
    //   - 쌍둥이·세상을 먹는 자처럼 몸이 여럿이면, 먼저 쓰러진 몸에서 때린 기록도 모아 둠
    //   - 골렘·문로드처럼 부위가 따로 있으면, 쓰러지는 순간 남아 있는 부위의 기록도 합침
    //  서버 / 싱글에서만 사용
    // ================================================================
    public static class BossCredit
    {
        static readonly Dictionary<string, bool[]> pending = new Dictionary<string, bool[]>();

        public static void Clear() => pending.Clear();

        // 몸 하나가 쓰러졌을 때: 그 몸을 때린 기록을 모아 둠
        public static void Merge(string group, NPC npc)
        {
            if (!pending.TryGetValue(group, out bool[] arr))
                pending[group] = arr = new bool[Main.maxPlayers];
            Or(arr, npc);
        }

        // 보스가 완전히 쓰러졌을 때: 인정할 플레이어 목록 (모아 둔 기록 + 이 NPC + 남아 있는 같은 보스의 부위)
        public static bool[] Collect(string group, NPC npc, int[] partTypes)
        {
            var result = new bool[Main.maxPlayers];
            if (pending.TryGetValue(group, out bool[] arr))
                Or(result, arr);
            pending.Remove(group);
            Or(result, npc);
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
        public override void OnWorldLoad() => BossCredit.Clear();
        public override void OnWorldUnload() => BossCredit.Clear();
    }
}
