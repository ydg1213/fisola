using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.Default;
using fisola.Content.Dialogue;
using fisola.Content.Hallucination.Boss;
using fisola.Content.Hallucination.Ouro;
using fisola.Content.Locale;

namespace fisola.Content.Hallucination.Sea
{
    // ================================================================
    //  정보의 바다 퀘스트 - 플레이어마다 저장
    //  [세 번째 계단 - 모두 내려놓지 않는] (두 번째 계단을 마치면 열림)
    //   1) 스폰의 피솔라 곁에 나타난 아스모데이우스에게 말을 걸면 대화 → 보스전
    //   2) 절망의 눈물 30개로 제단(또는 고대 조작기)에서 세 번째 계단 제작
    //   3) 할루 곁에 온 아스모데이우스에게 말을 걸면 시대의 핵 → 벽을 넘어서
    //  [네 번째 계단 - 경계 없음] (세 번째 계단을 마치면 열림)
    //   1) 스폰의 피솔라에게 말을 걸면 할루 앞으로 이동 → 보호막을 치는 알트린데(SeaSiege) → 보스전
    //   2) 열정의 톱니 20 + 철 주괴 10 + 루미나이트 주괴 10 → 네 번째 계단
    //   3) 할루 곁에 온 알트린데에게 말을 걸면 끝나는 고리 → 경계 없는 고리
    // ================================================================
    public static class SeaQuest
    {
        // ===== 조정하기 쉬운 숫자들 =====
        public const int TearCost = 30;                                  // 세 번째 계단
        public const int ToothCost = 20, IronCost = 10, LuminiteCost = 10;   // 네 번째 계단

        // 대화 Id와 기록 (저장에 쓰이므로 바꾸지 마세요)
        public const string AsmoTalkId = "Sea_Asmo", AsmoAgainId = "Sea_AsmoAgain", AsmoAfterId = "Sea_AsmoAfter";
        public const string CallId = "Sea_Call", SiegeId = "Sea_Siege", SiegeAgainId = "Sea_SiegeAgain", AltAfterId = "Sea_AltAfter";
        public const string ThirdId = "Sea_ThirdGive", FourthId = "Sea_FourthGive";       // 계단을 건넴 (완료)
        const string AsmoMetId = "Sea_AsmoMet", AltMetId = "Sea_AltMet";                  // 보스를 실제로 만남
        const string ThirdMadeId = "Sea_ThirdMade", ToldId = "Sea_Told";

        static bool Seen(Player p, string id) => p.GetModPlayer<DialoguePlayer>().Seen(id);
        static void Mark(Player p, string id) => p.GetModPlayer<DialoguePlayer>().MarkSeen(id);
        static bool Beaten(Player p, string key) => p.GetModPlayer<SerpentPlayer>().Has(key);
        static bool Busy(Player p) => p.GetModPlayer<SeaPlayer>().Waiting || SeaSiege.Active || Main.CurrentFrameFlags.AnyActiveBossNPC;

        // ---- 진행 상태 ----
        public static bool Open(Player p) => OuroQuest.Done(p);
        public static bool Met(Player p, bool altlinde) => Seen(p, altlinde ? AltMetId : AsmoMetId);
        // 이야기를 거쳐 만난 뒤에 쓰러뜨렸는지 (친구를 도와 먼저 잡았어도 이야기는 처음부터 볼 수 있음)
        public static bool Won(Player p, bool altlinde) => Met(p, altlinde) && Beaten(p, altlinde ? SeaLoot.AltKey : SeaLoot.AsmoKey);
        public static bool ThirdMade(Player p) => Seen(p, ThirdMadeId);
        public static bool ThirdDone(Player p) => Seen(p, ThirdId);
        public static bool FourthDone(Player p) => Seen(p, FourthId);
        public static bool CanCraftThird(Player p) => Seen(p, AsmoAfterId) && !ThirdDone(p);
        public static bool CanCraftFourth(Player p) => Seen(p, AltAfterId) && !FourthDone(p);

        // ---- 누가 어디에 보이는지 ----
        public static bool VisitorHere(Player p) =>
            Open(p) && !Seen(p, AsmoAfterId) && !Won(p, false) && !NPC.AnyNPCs(ModContent.NPCType<AsmodeiusBoss>());
        public static bool AsmoLivesHere(Player p) => ThirdMade(p);
        public static bool AltLivesHere(Player p) => Seen(p, AltAfterId);
        // 할루 곁의 두 NPC에게 말을 걸 수 있는지: 아스모데이우스는 퀘스트를 마치면 할 말이 없고, 알트린데는 계속 인사함
        // (지난 이야기는 둘 다 다시 나오지 않음)
        public static bool AsmoTalks(Player p) => AsmoLivesHere(p) && !ThirdDone(p);
        public static bool AltTalks(Player p) => AltLivesHere(p);

        // ---- 대화 조건 ----
        public static bool CanMeetAsmo(Player p) => VisitorHere(p) && !Busy(p);
        public static bool CanCall(Player p) =>
            ThirdDone(p) && !Seen(p, AltAfterId) && !Won(p, true) && HalluWorld.Generated && !Busy(p);
        public static bool AfterFight(Player p, bool altlinde) => Won(p, altlinde) && !SeaBoss.AnyAlive();
        public static bool CanGiveThird(Player p) =>
            AsmoTalks(p) && p.HasItem(ModContent.ItemType<ThirdStep>()) && AccessorySwap.Has<EraCore>(p);
        public static bool CanGiveFourth(Player p) =>
            AltTalks(p) && !FourthDone(p) && p.HasItem(ModContent.ItemType<FourthStep>()) && AccessorySwap.Has<EndingRing>(p);

        // ---- 대화가 끝났을 때 ----
        public static void Fight(Player p, bool altlinde, Vector2 from = default)
        {
            p.GetModPlayer<SeaPlayer>().Expect(altlinde);
            SeaBoss.Summon(p, altlinde, from);
        }

        public static void GiveThird(Player p)
        {
            Trade<ThirdStep, EraCore, BeyondWall>(p, "msg.gotBeyondWall");
            FText.Chat(L.T("sea4.start"), new Color(255, 150, 120));
        }

        public static void GiveFourth(Player p) => Trade<FourthStep, EndingRing, BoundlessRing>(p, "msg.gotBoundlessRing");

        static void Trade<TStep, TFrom, TTo>(Player p, string message) where TStep : ModItem where TFrom : ModItem where TTo : ModItem
        {
            if (!AccessorySwap.Upgrade<TFrom, TTo>(p))
                return;
            p.ConsumeItem(ModContent.ItemType<TStep>());
            FText.Chat(L.T(message), Color.Gold);
            SoundEngine.PlaySound(SoundID.AchievementComplete);
        }

        // 보스전 뒤의 대화가 끝났을 때: 계단을 만들 수 있게 됐다는 안내
        public static void AnnounceThird(Player p) => FText.Chat(L.T("sea.craft.third"), new Color(200, 170, 255));
        public static void AnnounceFourth(Player p) => FText.Chat(L.T("sea.craft.fourth"), new Color(255, 170, 130));

        // 계단은 있는데 바꿀 장신구가 없으면 알려 줌
        public static void RemindCore(Player p)
        {
            if (!ThirdDone(p) && p.HasItem(ModContent.ItemType<ThirdStep>()))
                FText.Chat(L.T("sea.need.core"), new Color(200, 170, 255));
        }

        public static void RemindRing(Player p)
        {
            if (!FourthDone(p) && p.HasItem(ModContent.ItemType<FourthStep>()))
                FText.Chat(L.T("sea.need.ring"), new Color(255, 170, 130));
        }

        // ---- SeaPlayer가 부름 ----
        internal static void MarkMet(Player p, bool altlinde)
        {
            if (Met(p, altlinde))
                return;
            Mark(p, altlinde ? AltMetId : AsmoMetId);
            FText.Chat(L.T(altlinde ? "sea.unlock.alt" : "sea.unlock.asmo"), altlinde ? new Color(255, 170, 130) : new Color(200, 170, 255));
        }

        internal static void Notice(Player p)
        {
            if (Open(p) && !Seen(p, ToldId))
            {
                Mark(p, ToldId);
                FText.Chat(L.T("sea3.start"), new Color(200, 170, 255));
            }
            if (!ThirdMade(p) && CanCraftThird(p) && p.HasItem(ModContent.ItemType<ThirdStep>()))
                Mark(p, ThirdMadeId);
        }
    }

    // 대화를 마친 뒤 보스가 정말 나타났는지 확인하고 기록함 (나타나지 않았으면 다시 말을 걸 수 있음)
    public class SeaPlayer : ModPlayer
    {
        const int WaitLimit = 300;     // 60 = 1초
        bool altlinde;
        int left;

        public bool Waiting => left > 0;

        public void Expect(bool forAltlinde)
        {
            altlinde = forAltlinde;
            left = WaitLimit;
        }

        public override void OnEnterWorld() => left = 0;

        public override void PostUpdate()
        {
            if (Player.whoAmI != Main.myPlayer)
                return;
            if (left > 0)
            {
                left--;
                if (NPC.AnyNPCs(altlinde ? ModContent.NPCType<AltlindeBoss>() : ModContent.NPCType<AsmodeiusBoss>()))
                {
                    left = 0;
                    SeaQuest.MarkMet(Player, altlinde);
                }
            }
            if (Main.GameUpdateCount % 30 == 0 && !DialogueManager.Active)
                SeaQuest.Notice(Player);
        }
    }

    // ================================================================
    //  장착 중이거나 인벤토리에 있는 장신구 하나를 더 좋은 것으로 바꿈
    //   찾는 순서: 장신구 칸 → 치장 칸 → 다른 모드가 더한 장신구 칸 → 인벤토리 → 다른 장비 세트
    //   붙어 있던 접두사(수식어)와 즐겨찾기는 그대로 이어짐
    // ================================================================
    public static class AccessorySwap
    {
        public static bool Has<T>(Player p) where T : ModItem => Find(p, ModContent.ItemType<T>(), out _, out _);

        public static bool Upgrade<TFrom, TTo>(Player p) where TFrom : ModItem where TTo : ModItem
        {
            if (!Find(p, ModContent.ItemType<TFrom>(), out Item old, out Action<Item> put))
                return false;
            Item made = new Item(ModContent.ItemType<TTo>());
            if (old.prefix > 0)
                made.Prefix(old.prefix);
            made.favorited = old.favorited;
            put(made);
            return true;
        }

        static bool Find(Player p, int type, out Item found, out Action<Item> put)
        {
            foreach (var (item, set) in Places(p))
                if (item != null && !item.IsAir && item.type == type)
                {
                    found = item;
                    put = set;
                    return true;
                }
            found = null;
            put = null;
            return false;
        }

        static IEnumerable<(Item, Action<Item>)> Places(Player p)
        {
            for (int i = 3; i < p.armor.Length; i++)
                if (i < 10 || i > 12)                  // 10~12는 치장 머리·몸·다리
                    yield return Slot(p.armor, i);

            AccessorySlotLoader loader = LoaderManager.Get<AccessorySlotLoader>();
            for (int i = 0; i < p.GetModPlayer<ModAccessorySlotPlayer>().SlotCount; i++)
            {
                ModAccessorySlot slot = loader.Get(i, p);
                yield return (slot.FunctionalItem, it => slot.FunctionalItem = it);
                yield return (slot.VanityItem, it => slot.VanityItem = it);
            }

            for (int i = 0; i < Main.InventorySlotsTotal; i++)
                yield return Slot(p.inventory, i);

            foreach (EquipmentLoadout set in p.Loadouts)
                for (int i = 3; i < set.Armor.Length; i++)
                    yield return Slot(set.Armor, i);
        }

        static (Item, Action<Item>) Slot(Item[] items, int i) => (items[i], it => items[i] = it);
    }
}
