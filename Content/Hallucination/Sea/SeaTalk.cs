using System;
using System.Collections.Generic;
using System.Linq;
using Terraria;
using fisola.Content.Dialogue;
using static fisola.Content.Dialogue.DialogueTrigger;

namespace fisola.Content.Hallucination.Sea
{
    // ================================================================
    //  정보의 바다 퀘스트의 대화
    //   한 장면에서 여러 명이 번갈아 말하므로, Scene이 말하는 사람마다 나눠서 차례로 이어 줍니다.
    //   번역은 dlg.(Id).(번호). 두 번째 사람부터는 Id 뒤에 _1, _2 ... 가 붙습니다. (예: dlg.Sea_Asmo_1.0)
    // ================================================================
    public static class SeaTalk
    {
        const string Asmo = DialogueEntry.Asmo, Alt = DialogueEntry.Alt, Halu = DialogueEntry.Halu, Self = DialogueEntry.Self;
        const string Fisola = null;            // 피솔라는 기본 대화창
        const string Inner = "sea_talk";       // 말을 걸어서는 나오지 않는 이어지는 대사

        public static List<DialogueEntry> Entries() => new[]
        {
            // ══ 세 번째 계단 ══
            // 스폰의 피솔라 곁에 나타난 아스모데이우스. 보스가 나타나기 전에 끊기면 처음부터 다시
            Scene(SeaQuest.AsmoTalkId, Talk, Asmo, p => SeaQuest.CanMeetAsmo(p) && !SeaQuest.Met(p, false), p => SeaQuest.Fight(p, false),
                (Asmo, new[] { "[Asmodeius]얘야... 이제 정보의 바다는 너희의 모든 것보다 크단다... 발버둥쳐봐야 뭐하니?" }),
                (Self, new[] { "(뭐지? 듣기만 해도 나른해져...)" }),
                (Asmo, new[] { "[Asmodeius]이제 눈을 감아..." }),
                (Fisola, new[] { "[Surprise](내 친구 괴롭히지 마!!)", "[Surprise](정신 차려!!)" }),
                (Self, new[] { "그래도... 이제 의미가 없다면..." }),
                (Fisola, new[] { "[Sorrow](너가 말했잖아! 그런 게 중요한 건 아니라고!)" }),
                (Self, new[] { "(정신이 든다. 저놈이 누군진 모르지만, 상대해야 해.)" })),
            // 졌을 때 다시 말을 걸면 바로 다시 싸움
            Scene(SeaQuest.AsmoAgainId, Talk, Asmo, p => SeaQuest.CanMeetAsmo(p) && SeaQuest.Met(p, false), p => SeaQuest.Fight(p, false),
                (Self, new[] { "(정신이 든다. 저놈이 누군진 모르지만, 상대해야 해.)" })),
            // 보스전이 끝난 뒤 (어디서든 자동으로)
            Scene(SeaQuest.AsmoAfterId, Auto, Inner, p => SeaQuest.AfterFight(p, false), SeaQuest.AnnounceThird,
                (Asmo, new[] { "[Asmodeius]내가... 너희들을 너무 얕봤군..." }),
                (Fisola, new[] { "[Happy](사과 한 번이면 돼. 그저 사과하고 함께하는거야.)" }),
                (Asmo, new[] { "[Asmodeius]..." })),
            // 할루 곁의 아스모데이우스: 세 번째 계단을 건네면 시대의 핵이 벽을 넘어서로 바뀜
            Scene(SeaQuest.ThirdId, Talk, Asmo, SeaQuest.CanGiveThird, SeaQuest.GiveThird, once: true,
                (Asmo, new[] { "[Asmodeius]..." })),
            Scene("Sea_AsmoIdle", Talk, Asmo, SeaQuest.AsmoTalks, SeaQuest.RemindCore,
                (Asmo, new[] { "[Asmodeius]..." })),

            // ══ 네 번째 계단 ══
            // 스폰의 피솔라: 할루의 긴급 연락 → 할루 앞으로 이동
            Scene(SeaQuest.CallId, Talk, DialogueEntry.Fisola, SeaQuest.CanCall, SeaSiege.Rush,
                (Fisola, new[] { "[Surprise](큰일이야! 하늘에 사는 친구한테서 긴급 연락이 왔어! 당장 가 보자!)" })),
            // 보호막을 치는 알트린데 앞에서 (SeaSiege가 시작함)
            Scene(SeaQuest.SiegeId, Talk, Inner, null, SeaSiege.Break,
                (Asmo, new[] { "[Asmodeius]왔니? 여기가 나 말고도 다른 이들의 눈에도 띈 모양이구나." }),
                (Alt, new[] { "[Altlinde]비켜라! 이곳도 이미 가짜가 너무 많아! 전부 쓸어버려야 해!" }),
                (Self, new[] { "여기 가짜가 어딨다는거냐?" }),
                (Alt, new[] { "[Altlinde]나, 너, 우리. 끝에 가면 전부 재가 되어야 해. 진실된 열정을 가진 이들에게 세계를 돌려주겠다!" }),
                (Halu, new[] { "[HaluCalm]보호막은 곧 깨져요. 이제 당신 차례입니다." })),
            Scene(SeaQuest.SiegeAgainId, Talk, Inner, null, SeaSiege.Break,
                (Halu, new[] { "[HaluCalm]보호막은 곧 깨져요. 이제 당신 차례입니다." })),
            // 보스전이 끝난 뒤 (어디서든 자동으로)
            Scene(SeaQuest.AltAfterId, Auto, Inner, p => SeaQuest.AfterFight(p, true), SeaQuest.AnnounceFourth,
                (Alt, new[] { "[Altlinde]어떻게... 어떻게... 남에게나 기대는 가짜들이..." }),
                (Self, new[] { "열정이라고 했었지? 네가 정말 열정을 믿는다면, 열정으로 함께 뭉친 이들을 모욕하지 마." }),
                (Alt, new[] { "[Altlinde]그런가.. 내가 틀렸다는 건가..." }),
                (Self, new[] { "너도 살아가야지." })),
            // 할루 곁의 알트린데: 네 번째 계단을 건네면 끝나는 고리가 경계 없는 고리로 바뀜
            Scene(SeaQuest.FourthId, Talk, Alt, SeaQuest.CanGiveFourth, SeaQuest.GiveFourth, once: true,
                (Alt, new[] { "[Altlinde]고맙다! 친구." })),
            // 인사말이라 퀘스트를 마친 뒤에도 계속 나옴
            Scene("Sea_AltIdle", Talk, Alt, SeaQuest.AltTalks, SeaQuest.RemindRing,
                (Alt, new[] { "[Altlinde]고맙다! 친구." })),
        }.SelectMany(s => s).ToList();

        static List<DialogueEntry> Scene(string id, DialogueTrigger trigger, string speaker, Func<Player, bool> condition, Action<Player> end,
            params (string box, string[] pages)[] parts) => Scene(id, trigger, speaker, condition, end, false, parts);

        static List<DialogueEntry> Scene(string id, DialogueTrigger trigger, string speaker, Func<Player, bool> condition, Action<Player> end,
            bool once, params (string box, string[] pages)[] parts)
        {
            var list = new List<DialogueEntry>();
            for (int i = 0; i < parts.Length; i++)
            {
                string next = $"{id}_{i + 1}";
                bool first = i == 0, last = i == parts.Length - 1;
                list.Add(new DialogueEntry(first ? id : $"{id}_{i}", first ? trigger : Talk, parts[i].pages,
                    condition: first ? condition : null,
                    onComplete: last ? end : p => DialogueManager.Start(next),
                    once: once, speaker: first ? speaker : Inner, box: parts[i].box));
            }
            return list;
        }
    }
}
