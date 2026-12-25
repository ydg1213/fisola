using System;
using Terraria;

namespace fisola.Content.Dialogue
{
    public enum DialogueTrigger
    {
        Talk, // NPC를 우클릭했을 때 (위에 있는 항목부터 조건을 검사해 첫 번째가 나옴)
        Auto  // 조건이 만족되면 자동으로 출력 (한 번만)
    }

    public class DialogueEntry
    {
        public string Id;                       // 고유 이름 (저장 기록에 쓰이므로 나중에 바꾸지 마세요)
        public DialogueTrigger Trigger;
        public string[] Pages;                  // 단락 목록 (한 번 클릭할 때마다 한 단락씩)
        public Func<Player, bool> Condition;    // null이면 항상 가능
        public Action<Player> OnComplete;       // 마지막 단락 뒤에 클릭해서 대화가 끝났을 때 실행
        public bool Once;                       // true면 한 번 본 뒤에는 다시 나오지 않음
        public string Speaker;                  // 우클릭으로 말을 거는 NPC (ITalkNpc.Speaker와 짝)
        public string Box;                      // 대화창 종류 (null = 기본, "halu" = 할루, "asmo" = 아스모데이우스, "alt" = 알트린데, "self" = 플레이어)

        // 선택지 (마지막 단락에서 버튼으로 표시). 고른 번호(0부터)가 OnChoice로 전달됩니다.
        // 번역은 dlg.(Id).c0, dlg.(Id).c1 ... 키로 넣습니다.
        public string[] Choices;
        public Action<Player, int> OnChoice;

        public const string Fisola = "fisola";
        public const string Halu = "halu";
        public const string Self = "self";      // 플레이어 자신의 대사 (단순한 대화창 + 내 캐릭터)
        public const string Asmo = "asmo";      // 아스모데이우스
        public const string Alt = "alt";        // 알트린데

        public DialogueEntry(string id, DialogueTrigger trigger, string[] pages,
            Func<Player, bool> condition = null, Action<Player> onComplete = null, bool once = true,
            string speaker = Fisola, string box = null)
        {
            Id = id;
            Trigger = trigger;
            Pages = pages;
            Condition = condition;
            OnComplete = onComplete;
            Once = once;
            Speaker = speaker;
            Box = box;
        }
    }
}