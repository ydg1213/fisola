using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.UI;
using fisola.Content.Dialogue;
using fisola.Content.Hallucination.Restore;
using fisola.Content.Locale;

namespace fisola.Content.Hallucination.Ouro
{
    // ================================================================
    //  우로보로스 퀘스트 [두 번째 계단 - 끝없이 이어진 길] - 플레이어마다 저장
    //   열리는 조건: 선물 퀘스트 [첫 계단]을 마침
    //   1) 할루에게 말을 걸면 할루의 질문 → 플레이어의 대답 → 할루 → 우로보로스가 나타남
    //   2) 우로보로스가 나타난 순간부터 소환 아이템 [허무의 부름]을 만들 수 있음 (져도 다시 도전)
    //   3) 우로보로스에게서 얻은 [끝없이 막힌 길] 20 + 빛의 영혼 10 + 어둠의 영혼 10 → [두 번째 계단]
    //   4) 할루에게 말을 걸면 [끝나는 고리] 지급
    // ================================================================
    public static class OuroQuest
    {
        public const int PathCost = 20, SoulCost = 10;   // 두 번째 계단
        public const int CallCost = 10;                  // 허무의 부름: 인간의 영혼 / 기계의 소망 / 척추뼈 각각

        // 대화 Id (저장 기록에 쓰이므로 바꾸지 마세요)
        public const string AskId = "Ouro_Ask", AnswerId = "Ouro_Answer", HeartId = "Ouro_Heart";
        public const string MetId = "Ouro_Met";          // 우로보로스를 실제로 만남 (소환 아이템 해금)
        public const string HaluId = "Ouro_Halu";        // 두 번째 계단을 건넴 (완료)
        public const string BossKey = "Ouroboros";       // SerpentPlayer의 처치 기록

        static bool Seen(Player p, string id) => p.GetModPlayer<DialoguePlayer>().Seen(id);

        public static bool Open(Player p) => GiftQuest.Done(p) || Seen(p, MetId);
        public static bool Met(Player p) => Seen(p, MetId);
        public static bool Done(Player p) => Seen(p, HaluId);
        public static bool Beaten(Player p) => p.GetModPlayer<SerpentPlayer>().Has(BossKey);

        // 할루의 질문을 들을 차례인지. 우로보로스가 나타나기 전에 끊기면 처음부터 다시 나옴
        public static bool CanAsk(Player p) =>
            GiftQuest.Done(p) && !Met(p) && !p.GetModPlayer<OuroPlayer>().Waiting && !Main.CurrentFrameFlags.AnyActiveBossNPC;

        public static bool CanGive(Player p) => Met(p) && !Done(p) && p.HasItem(ModContent.ItemType<SecondStep>());

        // 대화가 끝나면 하늘에 우로보로스가 나타남
        public static void Call(Player p)
        {
            p.GetModPlayer<OuroPlayer>().Waiting = true;
            Ouroboros.Summon(p, true);
        }

        public static void Give(Player p)
        {
            p.ConsumeItem(ModContent.ItemType<SecondStep>());
            p.QuickSpawnItem(p.GetSource_GiftOrReward(), ModContent.ItemType<EndingRing>());
            FText.Chat(L.T("msg.gotEndingRing"), Color.Gold);
            SoundEngine.PlaySound(SoundID.AchievementComplete);
        }
    }

    // 대화를 마친 뒤 우로보로스가 정말 나타났는지 확인하고 기록함
    public class OuroPlayer : ModPlayer
    {
        const int WaitLimit = 300;   // 이만큼 기다려도 나타나지 않으면 다시 말을 걸 수 있음 (60 = 1초)
        public bool Waiting;
        int waited;

        public override void OnEnterWorld() => Waiting = false;

        public override void PostUpdate()
        {
            if (!Waiting || Player.whoAmI != Main.myPlayer)
            {
                waited = 0;
                return;
            }
            if (NPC.AnyNPCs(ModContent.NPCType<Ouroboros>()))
            {
                Waiting = false;
                Player.GetModPlayer<DialoguePlayer>().MarkSeen(OuroQuest.MetId);
                FText.Chat(L.T("ouro.unlock"), new Color(130, 235, 255));
            }
            else if (++waited > WaitLimit)
                Waiting = false;
        }
    }

    // 우로보로스를 쓰러뜨린 월드인지 (보스 체크리스트의 표시에 사용). 처음 쓰러뜨리면 정보석이 생김 (InfoStone.cs)
    public class OuroWorld : ModSystem
    {
        public static bool Downed { get; private set; }

        public override void OnWorldLoad() => Downed = false;
        public override void OnWorldUnload() => Downed = false;
        public override void SaveWorldData(TagCompound tag) => tag["ouroDowned"] = Downed;
        public override void LoadWorldData(TagCompound tag) => Downed = tag.GetBool("ouroDowned");
        public override void NetSend(BinaryWriter writer) => writer.Write(Downed);
        public override void NetReceive(BinaryReader reader) => Downed = reader.ReadBoolean();

        // 서버 / 싱글
        public static void MarkDowned()
        {
            Downed = true;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.WorldData);
            InfoStoneWorld.OpenPath();
        }
    }

    // ================================================================
    //  첫 만남에서 우로보로스가 하는 말: 화면 위쪽에 크게 나타남
    //   보스의 타이머를 따라가므로 멀티에서도 모두에게 같은 때에, 각자의 언어로 보입니다.
    // ================================================================
    public class OuroSpeech : ModSystem
    {
        public const int Start0 = 90, Start1 = 290;      // 각 대사가 시작되는 때 (보스가 나타난 뒤, 60 = 1초)
        const int ShowTicks = 185, FadeTicks = 25;

        public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
        {
            int i = NPC.FindFirstNPC(ModContent.NPCType<Ouroboros>());
            if (i < 0 || Main.npc[i].ModNPC is not Ouroboros boss || !boss.FirstMeeting || boss.State != Ouroboros.Act.Intro)
                return;
            int index = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
            if (index < 0)
                return;
            float time = boss.Timer;
            layers.Insert(index, new LegacyGameInterfaceLayer("fisola: Ouroboros Speech", () =>
            {
                Draw(L.T("ouro.speech.0"), time - Start0);
                Draw(L.T("ouro.speech.1"), time - Start1);
                return true;
            }, InterfaceScaleType.UI));
        }

        static void Draw(string text, float t)
        {
            if (t < 0 || t > ShowTicks)
                return;
            float fade = Math.Min(1f, Math.Min(t / 15f, (ShowTicks - t) / FadeTicks));
            float uiW = Main.screenWidth / Main.UIScale, uiH = Main.screenHeight / Main.UIScale;
            float scale = 1.5f;
            float width = FText.Measure(text).X * scale;
            if (width > uiW * 0.9f)
                scale *= uiW * 0.9f / width;
            Vector2 at = new Vector2(uiW / 2f, uiH * 0.2f) + Main.rand.NextVector2Circular(1.6f, 1.6f);
            int shown = Math.Min(text.Length, (int)(t * 0.6f));
            // 글자가 하나씩 나와도 줄이 흔들리지 않게 왼쪽 끝을 고정함
            at.X -= FText.Measure(text).X * scale / 2f;
            FText.DrawBorderString(Main.spriteBatch, text, at, new Color(255, 214, 140) * fade, scale, 0f, 0.5f, shown);
        }
    }
}
