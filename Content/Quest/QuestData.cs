using System;
using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.ModLoader;
using fisola.Content.Dialogue;
using fisola.Content.Gauge;
using fisola.Content.Passive;
using fisola.Content.Skill;
using fisola.Content.Locale;

namespace fisola.Content.Quest
{
    public class QuestDef
    {
        // 이름과 설명 문장은 번역 표(Content/Lang/Strings.tsv)에 있습니다.
        //  퀘스트 이름·보스 이름 = boss.(보스 키), 패시브 = quest.(Id).passive / quest.(Id).desc
        public string Id;
        public string[] BossKeys;     // 처치 기록 키 (전부 잡아야 함)
        public object[] DescArgs = Array.Empty<object>();   // 패시브 설명의 {0}, {1}... 자리에 들어갈 값
        public string RequiresMod;    // 이 모드가 없으면 이 퀘스트는 존재하지 않음

        public string Title => L.T("boss." + BossKeys[0]);                               // 퀘스트 이름
        public string[] BossNames => BossKeys.Select(k => L.T("boss." + k)).ToArray();    // 툴팁에 표시할 이름 (BossKeys와 같은 순서)
        public string PassiveName => L.T($"quest.{Id}.passive");                          // 보상 패시브 이름
        public string PassiveDesc => L.F($"quest.{Id}.desc", DescArgs);                   // 보상 패시브 설명

        public string StartDialogueId => "Quest_" + Id + "_Start";
        public string ClearDialogueId => "Quest_" + Id + "_Clear";
    }

    public static class QuestLine
    {
        public const string SeaSerpent = "SeaSerpent";
        public const string Leviathan = "Leviathan";
        public const string Fishron = "Fishron";
        public const string OldDuke = "OldDuke";

        // ===== 퀘스트 표 (순서대로 진행됨. 이름과 설명은 여기서 고치세요) =====
        public static readonly QuestDef[] All =
        {
            new QuestDef
            {
                Id = SeaSerpent,
                BossKeys = new[]{"AquaticScourge"},
                DescArgs = new object[] { GuardBubblePlayer.RegenTicks / 60 },
                RequiresMod = SerpentProgress.CalamityModName,
            },
            new QuestDef
            {
                Id = Leviathan,
                BossKeys = new[]{"LeviathanAnahita"},
                DescArgs = new object[] { EnergyPlayer.ChargeTicks / 60, EnergyPlayer.BoostedChargeTicks / 60 },
                RequiresMod = SerpentProgress.CalamityModName,
            },
            new QuestDef
            {
                Id = Fishron,
                BossKeys = new[]{"DukeFishron"},
            },
            new QuestDef
            {
                Id = OldDuke,
                BossKeys = new[]{"OldDuke"},
                DescArgs = new object[] { SerpentSkillPlayer.BuffTicks / 60, SerpentSkillPlayer.BoostedBuffTicks / 60,
                                          (int)(SerpentSkillPlayer.BuffDamage * 100), (int)(SerpentSkillPlayer.BoostedBuffDamage * 100) },
                RequiresMod = SerpentProgress.CalamityModName,
            },
        };

        // 실제로 쓰는 퀘스트 (설치되지 않은 모드의 퀘스트는 제외). 모드 로딩이 끝난 뒤 채워짐
        public static QuestDef[] Active = All.Where(q => q.RequiresMod == null).ToArray();

        public static void Refresh()
        {
            Active = All.Where(q => q.RequiresMod == null || ModLoader.HasMod(q.RequiresMod)).ToArray();
        }

        public static QuestDef Get(string id) => Active.FirstOrDefault(q => q.Id == id);
        static int IndexOf(string id) => Array.FindIndex(Active, q => q.Id == id);

        // 기계 보스 3종 중 하나라도 잡았는지
        public static bool MechTriggered(Player p)
        {
            var sp = p.GetModPlayer<SerpentPlayer>();
            return sp.Has("Twins") || sp.Has("Destroyer") || sp.Has("SkeletronPrime");
        }

        // 시작 대화 조건: 기계 보스를 잡았고, 앞 퀘스트를 모두 깼고, 아직 이 퀘스트를 깨지 않음
        public static bool CanStart(Player p, string id)
        {
            int i = IndexOf(id);
            if (i < 0)
                return false;

            var qp = p.GetModPlayer<QuestPlayer>();
            if (qp.IsDone(id))
                return false;
            if (i > 0 && !qp.IsDone(Active[i - 1].Id))
                return false;

            return MechTriggered(p);
        }

        // 완료 대화 조건: 시작 대화를 봤고, 필요한 보스를 모두 잡음
        public static bool CanClear(Player p, string id)
        {
            QuestDef q = Get(id);
            if (q == null)
                return false;
            if (p.GetModPlayer<QuestPlayer>().IsDone(id))
                return false;
            if (!p.GetModPlayer<DialoguePlayer>().Seen(q.StartDialogueId))
                return false;

            var sp = p.GetModPlayer<SerpentPlayer>();
            return q.BossKeys.All(sp.Has);
        }

        // 월드에 이미 처치 기록이 있는지 (퀘스트 시작 전에 잡은 보스를 인정하기 위함)
        public static bool WorldFlag(string key)
        {
            switch (key)
            {
                case "DukeFishron": return NPC.downedFishron;
                case "AquaticScourge": return CalamityDowned("aquaticscourge");
                case "LeviathanAnahita": return CalamityDowned("anahitaleviathan");
                case "OldDuke": return CalamityDowned("oldduke");
            }
            return false;
        }

        static bool CalamityDowned(string alias)
        {
            if (!ModLoader.TryGetMod(SerpentProgress.CalamityModName, out Mod calamity))
                return false;
            try
            {
                return calamity.Call("GetBossDowned", alias) is bool b && b;
            }
            catch (Exception)
            {
                return false;
            }
        }

        // 무기 툴팁에 표시할 줄: 얻은 패시브 + 진행 중인 퀘스트
        public static List<string> GetTooltipLines(Player p)
        {
            var lines = new List<string>();
            var qp = p.GetModPlayer<QuestPlayer>();
            var dp = p.GetModPlayer<DialoguePlayer>();
            var sp = p.GetModPlayer<SerpentPlayer>();

            var gained = Active.Where(q => qp.IsDone(q.Id)).Select(q => q.PassiveName).ToList();
            if (gained.Count > 0)
                lines.Add(L.F("quest.tip.passives", L.Join(gained)));

            foreach (QuestDef q in Active)
            {
                if (qp.IsDone(q.Id))
                    continue;

                if (dp.Seen(q.StartDialogueId))
                {
                    var remaining = new List<string>();
                    for (int i = 0; i < q.BossKeys.Length; i++)
                    {
                        if (!sp.Has(q.BossKeys[i]))
                            remaining.Add(q.BossNames[i]);
                    }

                    lines.Add(remaining.Count > 0
                        ? L.F("quest.tip.progress", q.Title, L.Join(remaining))
                        : L.F("quest.tip.done", q.Title));
                }
                break; // 진행 중인(또는 열릴 차례인) 첫 퀘스트만 표시
            }

            return lines;
        }
    }

    public class QuestSystem : ModSystem
    {
        public override void PostSetupContent()
        {
            QuestLine.Refresh();
        }
    }
}