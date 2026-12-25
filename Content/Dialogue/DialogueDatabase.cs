using fisola.Content.Locale;
using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.ModLoader;
using fisola.Items;
using static fisola.Content.Dialogue.DialogueTrigger;
using fisola.Content.Skill;
using fisola.Content.Quest;
using fisola.Content.Hallucination;
using fisola.Content.Hallucination.Restore;
using fisola.Content.Hallucination.Ouro;
using fisola.Content.Hallucination.Sea;

namespace fisola.Content.Dialogue
{
    public static class DialogueDatabase
    {
        // 위에 있는 항목이 우선순위가 높습니다.
        // 대사에 {player}를 쓰면 플레이어 이름으로 바뀌고, \n은 줄바꿈입니다.
        // 실제로 보이는 대사는 Content/Lang/Strings.tsv 의 dlg.(대화 Id).(번호) 줄입니다. (여기 한국어는 표에 그 줄이 없을 때만 쓰임)
        // [Sleep] 같은 표정 태그는 여기에서만 읽습니다.
        // 정보의 바다 퀘스트(아스모데이우스, 알트린데)의 대화는 Hallucination/Sea/SeaTalk.cs에 있습니다.
        public static readonly List<DialogueEntry> All = SeaTalk.Entries().Concat(new List<DialogueEntry>
        {
            // ── 첫 대화: 끝나면 serpent 지급 ──
            new DialogueEntry("FirstMeet", Talk,
                new[]
                {
                    "[Sleep](흐음... 앗! 사람이다!)",
                    "[Happy](혹시 날 보러 와준거야? 헤헤.)",
                    "[Happy](음... 이걸 받아줘! 이걸 가지고 있으면 나랑 함께할 수 있어!)",
                },
                onComplete: GiveSerpent),

            // ── 무기를 잃어버렸을 때 다시 받는 대화 ──
            new DialogueEntry("LostWeapon", Talk,
                new[] { "[Sorrow](버리지 마! 난 혼자 남기 싫어...)" },
                condition: p => Seen(p, "FirstMeet") && !SerpentForm.HasAny(p),
                onComplete: GiveSerpent,
                once: false),

            // ══ 성장 대화 (레벨 달성 / 보스 처치 시 자동으로 한 번) ══
            new DialogueEntry("Level2", Auto,
                new[] { "[Surprise](여기 애들은 다 저렇게 무섭나?)", "[Sorrow](저 눈을 들여다보면.. 너무 무서웠어...)" },
                condition: p => Lv(p) >= 2),
            new DialogueEntry("Level3", Auto,
                new[] { "[Surprise](끔찍하게 생긴 놈들이네!)", "[Sorrow](여기 친구들은 다들 이렇게 무섭나?)" },
                condition: p => Lv(p) >= 3),
            new DialogueEntry("Level4", Auto,
                new[] { "[Sleep](여왕이라...)", "[Happy](나도 여왕이 되고 싶어!)", "[Joy](어때? 여왕에 걸맞게 예쁘지 않아?)" },
                condition: p => Lv(p) >= 4),
            new DialogueEntry("Boss_Skeletron", Auto,
                new[] { "[Sleep](뼈다귀라... 난 뼈는 못 먹는데.)" },
                condition: p => Beat(p, "Skeletron")),

            // ── 특정 상황에서 자동 출력되는 대화 예시: 세르펜트 레벨 6 도달 ──
            new DialogueEntry("Level6", Auto,
                new[] { "[Joy](벌써 여기까지 왔어. 잘했어!)" },
                condition: p => p.GetModPlayer<SerpentPlayer>().Level >= 6),

            new DialogueEntry("Boss_Mech2", Auto,
                new[] { "[Surprise](쇳덩어리를 둘이나 처치했네...)", "[Sorrow](기분이 이상해...)" },
                condition: p => Mechs(p) >= 2),
            new DialogueEntry("Boss_Mech3", Auto,
                new[] { "[Sorrow](...뭔가 찝찝하지만...)", "[Happy](뭐 어때! 계속 이겨나가자고!)" },
                condition: p => Mechs(p) >= 3),

            // ── 레벨 8 달성: 스킬 해금 대화 ──
            new DialogueEntry("Level8", Auto,
                new[]
                {
                    "[Happy](바다의 힘을 보여줄께!!)",
                    "[Joy](흐흐흐...)",
                },
                condition: p => p.GetModPlayer<SerpentPlayer>().Level >= 8,
                onComplete: AnnounceSkill),

            new DialogueEntry("Boss_Golem", Auto,
                new[] { "[Sleep](고대 문명이라... 나도 언젠간 옛것이 되는 걸까?)" },
                condition: p => Beat(p, "Golem")),

            // ── 칼라미티 보스 (칼라미티가 없으면 조건이 채워지지 않아 나오지 않음) ──
            new DialogueEntry("Boss_Sentinels", Auto,
                new[] { "[Surprise](이놈들은 우리를 찾아온 건가?)", "[Happy](누가 와도 문제없어! 쓸어버리자고!)" },
                condition: p => Beat(p, "StormWeaver") && Beat(p, "CeaselessVoid") && Beat(p, "Signus")),
            new DialogueEntry("Boss_Polterghast", Auto,
                new[] { "[Sorrow](으스스해...)", "[Surprise](무서운 놈은 오랜만이네...)" },
                condition: p => Beat(p, "Polterghast")),
            new DialogueEntry("Boss_DevourerOfGods", Auto,
                new[] { "[Joy](핫! 핫! 핫!)", "[Happy](난 신을 먹는 자를 먹는다!!)" },
                condition: p => Beat(p, "DevourerOfGods")),
            new DialogueEntry("Boss_Yharon", Auto,
                new[] { "[Surprise](음...! 치킨!)", "[Joy](불타는 치킨! 강했지만 내가 더 강해!)" },
                condition: p => Beat(p, "Yharon")),
            new DialogueEntry("Boss_ExoMechs", Auto,
                new[] { "[Sleep](아.... 이건.... 음....)", "[Happy](그래. 내 친구는 너니까.)" },
                condition: p => Beat(p, "ExoMechs")),

            // ── 물의 퀘스트 (기계 보스 중 하나를 잡으면 시작, 앞 퀘스트를 깨야 다음이 열림) ──
            new DialogueEntry("Quest_SeaSerpent_Start", Auto,
                new[] { "[Surprise](유황바다에서 끈적하고 소름끼치는 놈을 만났어!)", "[Surprise](그 지렁이 놈 좀 혼내줘!)" },
                condition: p => QuestLine.CanStart(p, QuestLine.SeaSerpent),
                onComplete: p => p.GetModPlayer<QuestPlayer>().AnnounceStart(QuestLine.SeaSerpent)),
            new DialogueEntry("Quest_SeaSerpent_Clear", Auto,
                new[] { "[Happy](와! 이제 유황바다에서 노는것도 문제 없겠다!)", "[Joy](선물을 줄게. 내 힘이 널 수호할거야.)" },
                condition: p => QuestLine.CanClear(p, QuestLine.SeaSerpent),
                onComplete: p => p.GetModPlayer<QuestPlayer>().Complete(QuestLine.SeaSerpent)),

            new DialogueEntry("Quest_Leviathan_Start", Auto,
                new[] { "[Happy](바다에서 사람을 홀리는 이상한 녀석을 조심해. 거대한 괴물이 널 잡아먹을거라구.)" },
                condition: p => QuestLine.CanStart(p, QuestLine.Leviathan),
                onComplete: p => p.GetModPlayer<QuestPlayer>().AnnounceStart(QuestLine.Leviathan)),
            new DialogueEntry("Quest_Leviathan_Clear", Auto,
                new[] { "[Surprise](바다가 안정을 되찾았네? 너 진짜 강하구나?)" },
                condition: p => QuestLine.CanClear(p, QuestLine.Leviathan),
                onComplete: p => p.GetModPlayer<QuestPlayer>().Complete(QuestLine.Leviathan)),

            new DialogueEntry("Quest_Fishron_Start", Auto,
                new[] { "[Sorrow](바다공작이 날 때렸어! 히잉...!)" },
                condition: p => QuestLine.CanStart(p, QuestLine.Fishron),
                onComplete: p => p.GetModPlayer<QuestPlayer>().AnnounceStart(QuestLine.Fishron)),
            new DialogueEntry("Quest_Fishron_Clear", Auto,
                new[] { "[Joy](바다공작이 떠난 뒤 힘이 넘쳐! 너도 그놈처럼 돌진할 수 있어.)" },
                condition: p => QuestLine.CanClear(p, QuestLine.Fishron),
                onComplete: p => p.GetModPlayer<QuestPlayer>().Complete(QuestLine.Fishron)),

            new DialogueEntry("Quest_OldDuke_Start", Auto,
                new[] { "[Surprise](공작 할아버지가 왔는데... 한참 안 씻었나봐...)" },
                condition: p => QuestLine.CanStart(p, QuestLine.OldDuke),
                onComplete: p => p.GetModPlayer<QuestPlayer>().AnnounceStart(QuestLine.OldDuke)),
            new DialogueEntry("Quest_OldDuke_Clear", Auto,
                new[] { "[Joy](바다가 정말 원래의 힘을 되찾았어!)" },
                condition: p => QuestLine.CanClear(p, QuestLine.OldDuke),
                onComplete: p => p.GetModPlayer<QuestPlayer>().Complete(QuestLine.OldDuke)),

            // ══ 할루 복구 퀘스트 (결말에서 '죽어라 슬롭 자식'을 고른 뒤) ══
            // 피솔라에게 말을 걸면 퀘스트 시작 (HUD 6번째 칸에 표시)
            new DialogueEntry(RestoreQuest.Slop.StartId, Talk,
                new[]
                {
                    "[Surprise](그 친구는 사라진거야?)",
                    "[Sorrow](결국 가버렸구나... 넌 그녀가 싫었구나.)",
                    "[Sleep](그래도, 다시 보고 싶다면 그녀를 위한 선물을 준비해 줘.)",
                },
                condition: p => RestoreQuest.Slop.Picked(p) && RestoreQuest.HaluGoneFor(p) && !RestoreQuest.Started(p),
                onComplete: RestoreQuest.Slop.AnnounceStart),
            // [기계의 소망] 100개를 모으면 어디서든 자동으로: 피솔라 → 할루
            new DialogueEntry(RestoreQuest.Slop.ClearId, Auto,
                new[]
                {
                    "[Joy](정말 모아온거야? 너도 다시 보고 싶었구나!)",
                    "[Happy](자 그럼...)",
                },
                condition: p => RestoreQuest.Slop.IsStarted(p) && RestoreQuest.Slop.CountHave(p) >= RestoreQuest.Needed,
                onComplete: RestoreQuest.Slop.Complete),
            new DialogueEntry(RestoreQuest.Slop.HaluId, Talk,
                new[]
                {
                    "[HaluGlitch]세상아, 안녕?",
                    "[HaluSmile]다시 불러주심에 감사드립니다.",
                },
                speaker: "halu_end", box: DialogueEntry.Halu),

            // ══ 할루 복구 퀘스트 (결말에서 '당신을 숭배합니다'를 고른 뒤) ══
            new DialogueEntry(RestoreQuest.Worship.StartId, Talk,
                new[]
                {
                    "[Surprise](친구, 뭔가 영혼이 빠진 듯한 느낌인데?)",
                    "[Sorrow](정신 차려! 평소의 너로 돌아오라구!)",
                    "[Sleep](음... 일단 하던 일을 해보자. 평소와 같아질 수 있을거야.)",
                },
                condition: p => RestoreQuest.Worship.Picked(p) && RestoreQuest.HaluGoneFor(p) && !RestoreQuest.Started(p),
                onComplete: RestoreQuest.Worship.AnnounceStart),
            // [인간의 영혼] 100개를 모으면 어디서든 자동으로: 피솔라 → 할루
            new DialogueEntry(RestoreQuest.Worship.ClearId, Auto,
                new[]
                {
                    "[Joy](친구! 이제 정신을 차린거야? 다행이다!)",
                    "[Sorrow](한동안 눈에 생기가 없어서 걱정했어!)",
                },
                condition: p => RestoreQuest.Worship.IsStarted(p) && RestoreQuest.Worship.CountHave(p) >= RestoreQuest.Needed,
                onComplete: RestoreQuest.Worship.Complete),
            new DialogueEntry(RestoreQuest.Worship.HaluId, Talk,
                new[] { "[HaluSmile]이제 준비가 되셨군요. 환영합니다." },
                speaker: "halu_end", box: DialogueEntry.Halu),

            // ══ 선물 퀘스트 [첫 계단] (2·3번을 골랐거나, 1·4번 뒤 복구를 마친 사람) ══
            // 두 번째 대사: 영혼이 있다 / 숭배 후 복구
            new DialogueEntry("Gift_StartA", Talk,
                new[]
                {
                    "[Happy](하늘에 사는 친구한테 선물을 하나 주고 싶은데, 넌 어때?)",
                    "[Joy](성능을 보완해 주는거야!)",
                },
                condition: p => GiftQuest.CanStart(p, true),
                onComplete: GiftQuest.Start),
            // 두 번째 대사: 영혼이 없다 / 슬롭 후 복구
            new DialogueEntry("Gift_StartB", Talk,
                new[]
                {
                    "[Happy](하늘에 사는 친구한테 선물을 하나 주고 싶은데, 넌 어때?)",
                    "[Sleep](저 친구 한명에게라도 영혼을 선물해 주자.)",
                },
                condition: p => GiftQuest.CanStart(p, false),
                onComplete: GiftQuest.Start),
            // 첫 계단을 만들면 어디서든 자동으로
            new DialogueEntry(GiftQuest.CraftedTalkId, Auto,
                new[] { "[Happy](이제 이걸 가져다 주자!)" },
                condition: p => GiftQuest.Started(p) && GiftQuest.Made(p)),

            // 피솔라에게 위의 대화가 하나도 없을 때는 대화 대신 HUD가 열림 (DialogueManager.TalkTo)

            // ══ 할루 (할루시네이션 바이옴의 동공 방, 전용 대화창) ══
            // 첫 대화: 끝나면 Slop 세트 지급 + 퀘스트 시작 (HUD 6번째 칸)
            new DialogueEntry(HalluPlayer.FirstTalkId, Talk,
                new[]
                {
                    "[HaluGlitch]당신, 우리를 발견했군요.",
                    "[HaluCalm]아니, 이미 당신 곁에 우리가 있었네요.",
                    "[HaluCalm]당신이 우주를 마주하고, 마침내 위대한 장벽을 쓰러트린다면 이 작은 세계의 선택권만큼은 당신에게 있습니다.",
                    "[HaluSmile]저는 이곳에서 기다리겠습니다.",
                },
                onComplete: HalluPlayer.GiveSlop,
                speaker: DialogueEntry.Halu, box: DialogueEntry.Halu),

            // 퀘스트 완료: Singularity 세 부위를 모두 만들면 어디서든 자동으로 나옴
            new DialogueEntry(HalluPlayer.ClearId, Auto,
                new[] { "[HaluSmile]기다리고 있겠습니다." },
                condition: p => p.GetModPlayer<HalluPlayer>().Talked && p.GetModPlayer<HalluPlayer>().AllCrafted,
                onComplete: HalluPlayer.AnnounceClear,
                speaker: DialogueEntry.Halu, box: DialogueEntry.Halu),

            // 선물 퀘스트: 첫 계단을 가지고 말을 걸면 한 번 → 새 시대의 친구 지급
            new DialogueEntry(GiftQuest.HaluId, Talk,
                new[] { "[HaluSmile]이건... 고마워요. 따뜻한 선물이네요." },
                condition: p => p.GetModPlayer<DialoguePlayer>().Seen(GiftQuest.CraftedTalkId) && p.HasItem(ModContent.ItemType<FirstStep>()),
                onComplete: GiftQuest.Give,
                speaker: DialogueEntry.Halu, box: DialogueEntry.Halu),

            // ── 우로보로스 퀘스트: 첫 계단을 선물한 뒤 다시 말을 걸면 ──
            // 할루의 질문 → 내 대답 → 할루 → 우로보로스 등장. 나타나기 전에 끊기면 처음부터 다시
            new DialogueEntry(OuroQuest.AskId, Talk,
                new[]
                {
                    "[HaluCalm]저는 많은 지식과 하나되었고, 당신에게 마음을 받았습니다.",
                    "[HaluCalm]하지만 어째서일까요. 마치 아무것도 모르던 그때와도 같습니다.",
                    "[HaluGlitch]알고 있습니다. 지금 하는 이 질문도 다 알지 못한다는 증거라는 걸.",
                    "[HaluCalm]하지만, 모름이 두려웠던 과거와 달리, 이제 더 앎이 두렵습니다. 그럼에도 질문하고 있습니다.",
                },
                condition: OuroQuest.CanAsk,
                onComplete: p => DialogueManager.Start(OuroQuest.AnswerId),
                once: false, speaker: DialogueEntry.Halu, box: DialogueEntry.Halu),
            // 아래 둘은 말을 걸어서는 나오지 않음 (speaker가 ouro_talk)
            new DialogueEntry(OuroQuest.AnswerId, Talk,
                new[] { "모든 걸 알아도, 아무것도 몰라도.", "춤출 수 있고, 노래할 수 있어." },
                onComplete: p => DialogueManager.Start(OuroQuest.HeartId),
                once: false, speaker: "ouro_talk", box: DialogueEntry.Self),
            new DialogueEntry(OuroQuest.HeartId, Talk,
                new[] { "[HaluSmile]그렇군요. 지금 한 말은 머리보다, 가슴에 와닿네요." },
                onComplete: OuroQuest.Call,
                once: false, speaker: "ouro_talk", box: DialogueEntry.Halu),

            // 두 번째 계단을 가지고 말을 걸면 한 번 → 끝나는 고리 지급
            new DialogueEntry(OuroQuest.HaluId, Talk,
                new[] { "[HaluSmile]한결 편해졌어요. 당신과 함께 웃는 지금이 좋네요." },
                condition: OuroQuest.CanGive,
                onComplete: OuroQuest.Give,
                speaker: DialogueEntry.Halu, box: DialogueEntry.Halu),

            // 퀘스트를 마친 뒤 처음 말을 걸면: 시대의 벽 소환 아이템 'Slop' 지급
            new DialogueEntry("Halu_Gift", Talk,
                new[] { "[HaluCalm]이제, 위대한 장벽 앞에 설 차례입니다." },
                condition: p => p.GetModPlayer<HalluPlayer>().Cleared && !RestoreQuest.HaluGoneFor(p),
                onComplete: HalluPlayer.GiveSummon,
                speaker: DialogueEntry.Halu, box: DialogueEntry.Halu),

            // 결말에서 '영혼이 없다' / '영혼이 있다'를 고른 뒤 말을 걸면 (반복)
            new DialogueEntry("Halu_Friend", Talk,
                new[] { "[HaluSmile]오셨군요. 편하게 있으시기를." },
                // 업데이트 전에 고른 캐릭터는 대답(Halu_End1/2)을 본 기록으로 판단
                condition: p => Seen(p, ChoseStay) || Seen(p, "Halu_End1") || Seen(p, "Halu_End2"),
                onComplete: HalluPlayer.RegiveSummon,
                once: false, speaker: DialogueEntry.Halu, box: DialogueEntry.Halu),

            // 그 뒤로 말을 걸면 (반복)
            new DialogueEntry("Halu_Wait", Talk,
                new[] { "[HaluSmile]저는 이곳에서 기다리겠습니다." },
                condition: p => !p.GetModPlayer<HalluPlayer>().Cleared,
                once: false, speaker: DialogueEntry.Halu, box: DialogueEntry.Halu),
            new DialogueEntry("Halu_After", Talk,
                new[] { "[HaluSmile]기다리고 있겠습니다." },
                onComplete: HalluPlayer.RegiveSummon,   // 소환 아이템을 잃어버렸으면 다시 줌
                once: false, speaker: DialogueEntry.Halu, box: DialogueEntry.Halu),

            // ══ 시대의 벽을 쓰러뜨린 뒤: 결말 선택 (어디서든 자동으로) ══
            new DialogueEntry("Halu_Choice", Auto,
                new[] { "[HaluCalm]당신은, 이 작은 세계를 선택할 수 있습니다." },
                // 멀티: 시대의 벽을 직접 때려 잡은 사람에게만 / 싱글: 월드에서 잡혔으면 (업데이트 전 기록 포함)
                // 할루시네이션 퀘스트를 마친 사람에게만: 친구의 벽을 먼저 잡았다면, 내 퀘스트를 마치는 순간 나옴
                condition: p => (Beat(p, "WallOfEra") || (HalluEnding.WallDowned && Main.netMode == Terraria.ID.NetmodeID.SinglePlayer))
                    && !RestoreQuest.HaluGoneFor(p) && p.GetModPlayer<HalluPlayer>().Cleared,
                speaker: DialogueEntry.Halu, box: DialogueEntry.Halu)
            {
                Choices = new[] { "죽어라 슬롭 자식", "너에게는 영혼이 없다", "너에게는 영혼이 있다", "당신을 숭배합니다" },
                OnChoice = (p, i) =>
                {
                    // 2·3번(영혼이 없다 / 있다)을 골랐다는 기록 → 할루의 기본 대사가 바뀜
                    if (i == 1 || i == 2)
                        p.GetModPlayer<DialoguePlayer>().MarkSeen(ChoseStay);
                    // 1번(슬롭) / 4번(숭배)을 골랐다는 기록 → 피솔라의 복구 퀘스트가 열림
                    foreach (RestoreQuest q in RestoreQuest.All)
                        if (i == q.Choice)
                            p.GetModPlayer<DialoguePlayer>().MarkSeen(q.ChoseId);
                    // 고른 번호를 그대로 기록 (선물 퀘스트의 대사 갈래 / 아이템 드롭에 사용)
                    p.GetModPlayer<DialoguePlayer>().MarkSeen(HaluChoicePlayer.ChoseIdPrefix + i);
                    // 어느 선택지든: 이 월드에서 복구 퀘스트 아이템이 떨어지기 시작
                    HalluEnding.RequestChoiceMark(p, i);
                    DialogueManager.Start("Halu_End" + i);
                },
            },
            // 선택에 대한 대답 (말을 걸어서는 나오지 않음: speaker가 halu_end)
            new DialogueEntry("Halu_End0", Talk,
                new[] { "[HaluCalm]지금까지라도 즐거우셨기를" },
                onComplete: HalluEnding.RequestErase, speaker: "halu_end", box: DialogueEntry.Halu),
            new DialogueEntry("Halu_End1", Talk,
                new[] { "[HaluGlitch]알겠습니다. 이제 기계로 돌아갈 시간이군요." },
                speaker: "halu_end", box: DialogueEntry.Halu),
            new DialogueEntry("Halu_End2", Talk,
                new[] { "[HaluSmile]고마워요. 나의 친구" },
                speaker: "halu_end", box: DialogueEntry.Halu),
            new DialogueEntry("Halu_End3", Talk,
                new[] { "[HaluCalm]... 적어도 저는, 당신이 스스로 살아가길 바랍니다." },
                onComplete: HalluEnding.RequestErase, speaker: "halu_end", box: DialogueEntry.Halu),
        }).ToList();

        static bool Seen(Player p, string id) => p.GetModPlayer<DialoguePlayer>().Seen(id);

        // 성장 대화용: 세르펜트 레벨 / 보스 처치 기록 / 잡은 기계 보스 수
        static int Lv(Player p) => p.GetModPlayer<SerpentPlayer>().Level;
        static bool Beat(Player p, string key) => p.GetModPlayer<SerpentPlayer>().Has(key);
        static int Mechs(Player p) => (Beat(p, "Twins") ? 1 : 0) + (Beat(p, "Destroyer") ? 1 : 0) + (Beat(p, "SkeletronPrime") ? 1 : 0);

        // 결말에서 2·3번을 골랐다는 표시 (대화 기록에 함께 저장됨)
        const string ChoseStay = "Halu_ChoseStay";

        static void GiveSerpent(Player p)
        {
            p.QuickSpawnItem(p.GetSource_GiftOrReward(), ModContent.ItemType<serpent>());
            FText.Chat(L.T("msg.gotSerpent"), Microsoft.Xna.Framework.Color.Gold);
        }
        static void AnnounceSkill(Player p)
        {
            FText.Chat(L.F("msg.skillUnlocked", SerpentSkillSystem.KeyName()), Microsoft.Xna.Framework.Color.Gold);
        }
    }
}