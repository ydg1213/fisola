using fisola.Content.Locale;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using fisola.Content.Dialogue;

namespace fisola.Content.Quest
{
    public class QuestPlayer : ModPlayer
    {
        private HashSet<string> done = new HashSet<string>(); // 완료한 퀘스트 (= 얻은 패시브)

        public bool IsDone(string id) => done.Contains(id);

        // 시작 대화가 끝났을 때 호출
        public void AnnounceStart(string id)
        {
            QuestDef q = QuestLine.Get(id);
            if (q == null || Player.whoAmI != Main.myPlayer)
                return;

            FText.Chat(L.F("msg.questStart", q.Title, L.Join(q.BossNames)), Color.Gold);
        }

        // 완료 대화가 끝났을 때 호출: 퀘스트 완료 + 패시브 획득
        public void Complete(string id)
        {
            if (!done.Add(id))
                return;

            QuestDef q = QuestLine.Get(id);
            if (q == null || Player.whoAmI != Main.myPlayer)
                return;

            FText.Chat(L.F("msg.questDone", q.Title, q.PassiveName), Color.Gold);
            Main.NewText(q.PassiveDesc, Color.LightSkyBlue);
        }

        // 진행 중인 퀘스트의 보스가 이미 월드에서 처치됐다면 기록으로 인정 (1초마다)
        // 싱글에서만: 멀티에서는 그 보스를 직접 때린 사람만 인정 (SerpentBossTracker)
        public override void PostUpdate()
        {
            if (Main.netMode != Terraria.ID.NetmodeID.SinglePlayer)
                return;
            if (Player.whoAmI != Main.myPlayer || Main.GameUpdateCount % 60 != 0)
                return;

            var dp = Player.GetModPlayer<DialoguePlayer>();
            var sp = Player.GetModPlayer<SerpentPlayer>();

            foreach (QuestDef q in QuestLine.Active)
            {
                if (done.Contains(q.Id) || !dp.Seen(q.StartDialogueId))
                    continue;

                foreach (string key in q.BossKeys)
                {
                    if (!sp.Has(key) && QuestLine.WorldFlag(key))
                        sp.Defeat(key);
                }
            }
        }

        public override void SaveData(TagCompound tag)
        {
            tag["questDone"] = done.ToList();
        }

        public override void LoadData(TagCompound tag)
        {
            done = new HashSet<string>(tag.GetList<string>("questDone"));
        }
    }
}