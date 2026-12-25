using Terraria;

namespace fisola.Content.Dialogue
{
    // 우클릭으로 대화할 수 있는 NPC가 지키는 약속.
    // 새 캐릭터는 이것만 구현하면 DialogueManager를 고치지 않아도 말을 걸 수 있습니다.
    public interface ITalkNpc
    {
        string Speaker { get; }          // DialogueEntry.Speaker와 짝이 되는 이름
        bool VisibleTo(Player player);   // 이 플레이어의 진행도에서 보이는지 (멀티에서는 사람마다 다름)
    }
}
