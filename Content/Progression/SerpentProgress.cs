using fisola.Content.Locale;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using fisola.Content.Net;

namespace fisola
{
    // ===== 성장 표 (여기만 고치면 밸런스 조정 가능) =====
    public static class SerpentProgress
    {
        // 멀티플레이 메시지 번호는 Content/Net/FisolaNet.cs에 모여 있습니다.
        public const int BaseDamage = 10;          // 레벨 1 공격력
        public const float RangeMultiplier = 1.5f; // 6레벨 이후 검기 사거리 배율
        public const string ProvidenceKey = "Providence"; // 이 기록이 있으면 패시브 [별을 꺼트리는 대양] 해금
        public const string CalamityModName = "CalamityMod";

        public class Stage
        {
            public int Level;        // 이 단계를 클리어하면 도달하는 레벨
            public int Damage;       // 그 레벨의 공격력
            public string[] Keys;    // 필요한 보스 키 (전부 잡아야 함)
            public string[] Names => Keys.Select(k => L.T("boss." + k)).ToArray();   // 툴팁에 표시할 이름 (번역 표의 boss.키)
            public string RequiresMod; // 이 모드가 없으면 이 단계는 존재하지 않음 (null이면 항상 존재)

            public Stage(int level, int damage, string[] keys, string[] names, string requiresMod = null)
            {
                Level = level; Damage = damage; Keys = keys; RequiresMod = requiresMod;
            }
        }

        // 순서대로 클리어해야 레벨이 오릅니다 (레벨 = 인덱스 + 2)
        public static readonly Stage[] Stages =
        {
            new Stage(2, 24,  new[]{"EyeOfCthulhu"},  new[]{"크툴루의 눈"}),
            new Stage(3, 27,  new[]{"BrainOrEater"},  new[]{"크툴루의 뇌 또는 세상을 먹는 자"}),
            new Stage(4, 32,  new[]{"QueenBee"},      new[]{"여왕벌"}),
            new Stage(5, 40,  new[]{"Skeletron"},     new[]{"스켈레트론"}),
            new Stage(6, 58,  new[]{"WallOfFlesh"},   new[]{"월 오브 플래시"}),
            new Stage(7, 78,  new[]{"Twins", "Destroyer", "SkeletronPrime"},
                              new[]{"쌍둥이", "파괴자", "스켈레트론 프라임"}),
            new Stage(8, 96,  new[]{"Plantera"},      new[]{"플랜테라"}),
            new Stage(9, 118, new[]{"Golem"},         new[]{"골렘"}),
            new Stage(10, 142, new[]{"Cultist"},      new[]{"광신도"}),
            new Stage(11, 174, new[]{"MoonLord"},     new[]{"문로드"}),

            // ── 칼라미티 연동 구간 (칼라미티가 없으면 자동으로 빠짐) ──
            new Stage(12, 300,  new[]{"Providence"},   new[]{"프로비던스"}, CalamityModName),
            new Stage(13, 390,  new[]{"StormWeaver", "CeaselessVoid", "Signus"},
                                new[]{"스톰 위버", "끝없는 공허", "시그누스"}, CalamityModName),
            new Stage(14, 520,  new[]{"Polterghast"},  new[]{"폴터가스트"}, CalamityModName),
            new Stage(15, 710,  new[]{"DevourerOfGods"}, new[]{"디오갓"}, CalamityModName),
            new Stage(16, 940,  new[]{"Yharon"},       new[]{"야론"}, CalamityModName),
            new Stage(17, 1250, new[]{"ExoMechs"},     new[]{"엑소 메카"}, CalamityModName),
        };

        // 실제로 쓰는 단계 목록 (설치되지 않은 모드의 단계는 제외). 모드 로딩이 끝난 뒤 채워짐
        public static Stage[] ActiveStages = Stages.Where(s => s.RequiresMod == null).ToArray();

        public static void RefreshActiveStages()
        {
            ActiveStages = Stages.Where(s => s.RequiresMod == null || ModLoader.HasMod(s.RequiresMod)).ToArray();
        }

        public static int GetDamage(int level)
        {
            if (level <= 1) return BaseDamage;
            return Stages[Math.Min(level, Stages.Length + 1) - 2].Damage;
        }
    }

    public class SerpentProgressSystem : ModSystem
    {
        public override void PostSetupContent()
        {
            SerpentProgress.RefreshActiveStages();
        }
    }

    // ===== 플레이어별 보스 처치 기록 =====
    public class SerpentPlayer : ModPlayer
    {
        private HashSet<string> defeated = new HashSet<string>();

        // 앞 단계부터 차례로 클리어된 만큼만 레벨 상승 (건너뛰기 불가)
        // 나중 보스를 이미 잡아뒀다면, 앞 단계를 잡는 순간 한꺼번에 오름
        public int Level
        {
            get
            {
                int level = 1;
                foreach (var stage in SerpentProgress.ActiveStages)
                {
                    if (stage.Keys.All(defeated.Contains))
                        level = stage.Level;
                    else
                        break;
                }
                return level;
            }
        }

        public bool Has(string key) => defeated.Contains(key);

        public void Defeat(string key)
        {
            if (defeated.Contains(key)) return;

            int before = Level;
            defeated.Add(key);
            int after = Level;

            if (Player.whoAmI != Main.myPlayer)
                return;

            if (after > before)
                FText.Chat(L.F("msg.levelUp", after), Color.Gold);

            if (key == SerpentProgress.ProvidenceKey)
                FText.Chat(L.T("msg.providence"), Color.Gold);
        }

        public override void SaveData(TagCompound tag)
        {
            tag["defeated"] = defeated.ToList();
        }

        public override void LoadData(TagCompound tag)
        {
            defeated = new HashSet<string>(tag.GetList<string>("defeated"));
        }
    }

    // ===== 바닐라 보스 처치 감지 =====
    public class SerpentBossTracker : GlobalNPC
    {
        private static string GetKey(NPC npc)
        {
            switch (npc.type)
            {
                case NPCID.EyeofCthulhu: return "EyeOfCthulhu";
                case NPCID.BrainofCthulhu: return "BrainOrEater";
                // 세상을 먹는 자는 마지막 조각이 boss 상태가 됩니다
                case NPCID.EaterofWorldsHead:
                case NPCID.EaterofWorldsBody:
                case NPCID.EaterofWorldsTail:
                    return npc.boss ? "BrainOrEater" : null;
                case NPCID.QueenBee: return "QueenBee";
                case NPCID.SkeletronHead: return "Skeletron";
                case NPCID.WallofFlesh: return "WallOfFlesh";
                // 쌍둥이는 둘 다 쓰러져야 인정
                case NPCID.Retinazer: return NPC.AnyNPCs(NPCID.Spazmatism) ? null : "Twins";
                case NPCID.Spazmatism: return NPC.AnyNPCs(NPCID.Retinazer) ? null : "Twins";
                case NPCID.TheDestroyer: return "Destroyer";
                case NPCID.SkeletronPrime: return "SkeletronPrime";
                case NPCID.Plantera: return "Plantera";
                case NPCID.Golem: return "Golem";
                case NPCID.CultistBoss: return "Cultist";
                case NPCID.DukeFishron: return "DukeFishron";
                case NPCID.Deerclops: return "Deerclops";   // 맥동의 진주 해금에 사용
                case NPCID.MoonLordCore: return "MoonLord";
            }
            return null;
        }

        // 보스별 부위 (부위를 때린 플레이어도 처치에 참여한 것으로 인정)
        static readonly Dictionary<string, int[]> Parts = new Dictionary<string, int[]>
        {
            ["BrainOrEater"] = new int[] { NPCID.BrainofCthulhu, NPCID.Creeper, NPCID.EaterofWorldsHead, NPCID.EaterofWorldsBody, NPCID.EaterofWorldsTail },
            ["Skeletron"] = new int[] { NPCID.SkeletronHead, NPCID.SkeletronHand },
            ["WallOfFlesh"] = new int[] { NPCID.WallofFlesh, NPCID.WallofFleshEye },
            ["Twins"] = new int[] { NPCID.Retinazer, NPCID.Spazmatism },
            ["Destroyer"] = new int[] { NPCID.TheDestroyer, NPCID.TheDestroyerBody, NPCID.TheDestroyerTail },
            ["SkeletronPrime"] = new int[] { NPCID.SkeletronPrime, NPCID.PrimeCannon, NPCID.PrimeSaw, NPCID.PrimeVice, NPCID.PrimeLaser },
            ["Plantera"] = new int[] { NPCID.Plantera, NPCID.PlanterasHook, NPCID.PlanterasTentacle },
            ["Golem"] = new int[] { NPCID.Golem, NPCID.GolemHead, NPCID.GolemHeadFree, NPCID.GolemFistLeft, NPCID.GolemFistRight },
            ["MoonLord"] = new int[] { NPCID.MoonLordCore, NPCID.MoonLordHand, NPCID.MoonLordHead, NPCID.MoonLordFreeEye },
        };

        // 이 NPC가 어느 보스의 몸·부위인지 (때린 기록을 모아 둘 묶음 이름)
        static string GroupOf(NPC npc)
        {
            foreach (var kv in Parts)
                if (Array.IndexOf(kv.Value, npc.type) >= 0)
                    return kv.Key;
            return GetKey(npc);
        }

        public override void OnKill(NPC npc)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            BossCredit.RememberPart(npc);

            // 칼라미티 보스: 때린 기록을 잠시 모아 둠 (처치 판정은 CalamityBossWatcher가 함)
            if (npc.ModNPC != null && npc.ModNPC.Mod.Name == SerpentProgress.CalamityModName && (npc.boss || npc.realLife >= 0))
                CalamityBossWatcher.RememberHits(npc);

            string key = npc.type == ModContent.NPCType<Content.Hallucination.Boss.WallOfEra>() ? "WallOfEra" : GetKey(npc);
            string group = key ?? GroupOf(npc);
            if (group == null)
                return;

            if (key == null)
            {
                BossCredit.Merge(group, npc);   // 아직 보스가 남아 있음 (쌍둥이의 첫째 등)
                return;
            }
            Parts.TryGetValue(group, out int[] parts);
            Award(key, BossCredit.Collect(group, npc, parts));
        }

        // 처치 기록을 줌. who = 그 보스를 한 번이라도 때린 플레이어
        //  멀티: 때린 사람에게만 (아무도 안 때렸으면 아무에게도 주지 않음)
        //  싱글: 용암·함정 등으로 쓰러져 때린 기록이 없어도 내 처치로 인정
        public static void Award(string key, bool[] who)
        {
            bool everyone = Main.netMode == NetmodeID.SinglePlayer;
            if (!everyone && who == null)
                return;
            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player p = Main.player[i];
                if (!p.active || (!everyone && !who[i]))
                    continue;

                if (Main.netMode == NetmodeID.SinglePlayer)
                {
                    p.GetModPlayer<SerpentPlayer>().Defeat(key);
                }
                else if (Main.netMode == NetmodeID.Server) // 서버: 그 클라이언트에게 알림
                {
                    ModPacket packet = FisolaNet.Packet(FisolaNet.BossDefeated);
                    packet.Write(key);
                    packet.Send(toClient: i);
                }
            }
        }

        // 클라이언트: 서버가 보낸 처치 기록을 내 캐릭터에 저장
        public static void HandlePacket(BinaryReader reader)
        {
            string key = reader.ReadString();
            if (Main.netMode == NetmodeID.MultiplayerClient)
                Main.LocalPlayer.GetModPlayer<SerpentPlayer>().Defeat(key);
        }
    }

    // ===== 칼라미티 보스 처치 감지 =====
    public class CalamityBossWatcher : ModSystem
    {
        // (칼라미티의 조회 이름, 우리 기록 키)
        static readonly (string alias, string key)[] Watched =
        {
            ("providence",     "Providence"),
            ("stormweaver",    "StormWeaver"),
            ("ceaselessvoid",  "CeaselessVoid"),
            ("signus",         "Signus"),
            ("polterghast",    "Polterghast"),
            ("devourerofgods", "DevourerOfGods"),
            ("yharon",         "Yharon"),
            ("exomechs",       "ExoMechs"),
            ("aquaticscourge",   "AquaticScourge"),
            ("anahitaleviathan", "LeviathanAnahita"),
            ("oldduke",          "OldDuke"),
        };

        const int CheckInterval = 30;   // 검사 간격 (60 = 1초)
        const int WarmupTicks = 180;    // 월드를 연 직후에는 현재 상태만 기록 (이미 잡은 보스를 새로 잡은 것으로 보지 않기 위함)

        static readonly Dictionary<string, bool> last = new Dictionary<string, bool>();
        int warmup;

        // ---- 때린 플레이어 판정 ----
        // 칼라미티 NPC 이름 → 우리 기록 키 (여러 몸인 보스는 모두 쓰러져야 인정)
        static readonly Dictionary<string, string[]> Bodies = new Dictionary<string, string[]>
        {
            ["Providence"] = new[] { "Providence" },
            ["StormWeaver"] = new[] { "StormWeaverHead" },
            ["CeaselessVoid"] = new[] { "CeaselessVoid" },
            ["Signus"] = new[] { "Signus" },
            ["Polterghast"] = new[] { "Polterghast" },
            ["DevourerOfGods"] = new[] { "DevourerofGodsHead" },
            ["Yharon"] = new[] { "Yharon" },
            ["ExoMechs"] = new[] { "AresBody", "ThanatosHead", "Artemis", "Apollo" },
            ["AquaticScourge"] = new[] { "AquaticScourgeHead" },
            ["LeviathanAnahita"] = new[] { "Leviathan", "Anahita" },
            ["OldDuke"] = new[] { "OldDuke" },
        };
        static readonly Dictionary<string, bool[]> lastCredit = new Dictionary<string, bool[]>();   // 키별 마지막 처치의 인정 대상
        static bool[] recentHits;                // 이름을 모르는 칼라미티 보스를 대비한 최근 기록
        static uint recentTick;
        const uint RecentWindow = 600;           // 10초

        // 칼라미티 보스(또는 그 몸)가 쓰러질 때 SerpentBossTracker가 부름 (서버 / 싱글)
        public static void RememberHits(NPC npc)
        {
            if (recentHits == null || Main.GameUpdateCount - recentTick > RecentWindow)
                recentHits = new bool[Main.maxPlayers];
            recentTick = Main.GameUpdateCount;
            for (int i = 0; i < Main.maxPlayers; i++)
                if (npc.playerInteraction[i])
                    recentHits[i] = true;

            string name = npc.ModNPC.Name;
            foreach (var kv in Bodies)
            {
                if (Array.IndexOf(kv.Value, name) < 0)
                    continue;
                string group = "cal:" + kv.Key;
                BossCredit.Merge(group, npc);
                if (AnyAlive(kv.Value, npc.whoAmI))
                    return;   // 아직 다른 몸이 남아 있음
                bool[] who = BossCredit.Collect(group, npc, null);
                lastCredit[kv.Key] = who;
                SerpentBossTracker.Award(kv.Key, who);   // 이미 잡은 보스를 다시 잡아도 이번에 때린 사람은 인정
                return;
            }
        }

        // 게임을 나간 플레이어의 기록을 지움
        public static void ForgetPlayer(int player)
        {
            if (recentHits != null)
                recentHits[player] = false;
            foreach (bool[] who in lastCredit.Values)
                who[player] = false;
        }

        static bool AnyAlive(string[] names, int except)
        {
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC o = Main.npc[i];
                if (i != except && o.active && o.life > 0 && o.ModNPC != null
                    && o.ModNPC.Mod.Name == SerpentProgress.CalamityModName && Array.IndexOf(names, o.ModNPC.Name) >= 0)
                    return true;
            }
            return false;
        }

        public override void OnWorldLoad()
        {
            last.Clear();
            lastCredit.Clear();
            recentHits = null;
            warmup = WarmupTicks;
        }

        public override void OnWorldUnload()
        {
            last.Clear();
            lastCredit.Clear();
            recentHits = null;
        }

        public override void PostUpdateEverything()
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;
            if (Main.GameUpdateCount % CheckInterval != 0)
                return;
            if (!ModLoader.TryGetMod(SerpentProgress.CalamityModName, out Mod calamity))
                return;

            bool snapshotOnly = warmup > 0;
            if (warmup > 0)
                warmup = Math.Max(0, warmup - CheckInterval);

            foreach (var (alias, key) in Watched)
            {
                bool now = IsDowned(calamity, alias);
                last.TryGetValue(alias, out bool before);
                last[alias] = now;

                // 처음 잡혔다는 표시가 켜짐: 위에서 이미 인정했다면 같은 사람에게 한 번 더(중복은 무시됨),
                // 이름을 몰라 인정하지 못했다면 최근 10초 안에 칼라미티 보스를 때린 사람에게
                if (!snapshotOnly && now && !before)
                {
                    if (!lastCredit.TryGetValue(key, out bool[] who))
                        who = recentHits != null && Main.GameUpdateCount - recentTick <= RecentWindow ? recentHits : null;
                    SerpentBossTracker.Award(key, who);
                }
            }
        }

        static bool IsDowned(Mod calamity, string alias)
        {
            try
            {
                return calamity.Call("GetBossDowned", alias) is bool b && b;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}