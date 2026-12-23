using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;
using fisola.Content.Dialogue;
using fisola.Content.Locale;
using fisola.Content.Net;

namespace fisola.Content.Hallucination.Restore
{
    // ================================================================
    //  할루 복구 퀘스트 - 결말에서 할루를 지운 선택지마다 한 갈래씩
    //   - 슬롭(1번)  : [기계의 소망] 100개
    //   - 숭배(4번)  : [인간의 영혼] 100개
    //  결말 선택지를 고른 플레이어는 문로드 이후의 보스를 (때려서) 잡을 때마다 25개씩 받음.
    //  어느 아이템인지는 그 플레이어가 고른 선택지로 정함 (숭배 → 인간의 영혼, 나머지 → 기계의 소망)
    //  싱글에서는 할루와 바이옴이 월드에서 사라지고, 멀티에서는 고른 사람에게만 할루가 보이지 않음
    //  어떤 보스가 '문로드 이후'인지는 Boss Checklist 모드의 진행도 값으로 판정합니다. (없으면 떨어지지 않음)
    // ================================================================
    public class RestoreQuest
    {
        public const int DropAmount = 25;      // 보스 하나당 떨어지는 개수
        public const int Needed = 100;         // 퀘스트 완료에 필요한 개수

        // ---- 갈래 정보 (대화 Id는 저장 기록에 쓰이므로 바꾸지 마세요) ----
        public int Choice;          // 결말 선택지 번호 (0 = 슬롭, 3 = 숭배)
        public string ChoseId;      // 선택지를 고른 순간 남기는 기록
        public string StartId;      // 피솔라에게 퀘스트를 받음
        public string ClearId;      // 100개를 모아 완료
        public string HaluId;       // 완료 뒤 할루의 대사
        public string Key;          // 번역 키 앞부분 (restore / worship)
        public Func<int> ItemType;

        public static readonly RestoreQuest Slop = new RestoreQuest
        {
            Choice = 0, ChoseId = "Halu_ChoseSlop", StartId = "Restore_Start", ClearId = "Restore_Clear", HaluId = "Restore_Halu",
            Key = "restore", ItemType = () => ModContent.ItemType<MachineWish>(),
        };
        public static readonly RestoreQuest Worship = new RestoreQuest
        {
            Choice = 3, ChoseId = "Halu_ChoseWorship", StartId = "Worship_Start", ClearId = "Worship_Clear", HaluId = "Worship_Halu",
            Key = "worship", ItemType = () => ModContent.ItemType<HumanSoul>(),
        };
        public static readonly RestoreQuest[] All = { Slop, Worship };

        static bool Seen(Player p, string id) => p.GetModPlayer<DialoguePlayer>().Seen(id);

        // 이 선택지를 골랐는지 (업데이트 전에 고른 캐릭터는 대답 대사를 본 기록으로 판단)
        public bool Picked(Player p) => Seen(p, ChoseId) || Seen(p, "Halu_End" + Choice);
        public bool IsStarted(Player p) => Seen(p, StartId);
        public bool IsDone(Player p) => Seen(p, ClearId);
        public int CountHave(Player p) => p.CountItem(ItemType(), Needed);

        // 지금 진행 중인(또는 마친) 갈래. 없으면 null
        public static RestoreQuest Current(Player p) => All.FirstOrDefault(q => q.IsStarted(p));
        public static bool Started(Player p) => Current(p) != null;
        public static bool Done(Player p) => Current(p)?.IsDone(p) == true;

        // 이 플레이어가 슬롭·숭배를 고르고 아직 복구 퀘스트를 마치지 않았는지
        public static bool Pending(Player p) => All.Any(q => q.Picked(p) && !q.IsDone(p));

        // 이 플레이어에게 할루가 사라진 상태인지 (그 사람의 진행도로 판단. 싱글은 월드에서 지워진 경우도 포함)
        public static bool HaluGoneFor(Player p) =>
            Pending(p) || (Main.netMode == NetmodeID.SinglePlayer && HalluEnding.Erased);

        public void AnnounceStart(Player p)
        {
            FText.Chat(L.T(Key + ".start"), new Color(130, 235, 255));
            SoundEngine.PlaySound(SoundID.MenuOpen);
        }

        // 완료: 100개를 가져가고 바이옴을 되살린 뒤 할루가 말함
        public void Complete(Player p)
        {
            int type = ItemType();
            int left = Needed;
            for (int i = 0; i < 58 && left > 0; i++)
            {
                Item it = p.inventory[i];
                if (it.type != type || it.stack <= 0) continue;
                int take = Math.Min(left, it.stack);
                it.stack -= take;
                left -= take;
                if (it.stack <= 0) it.TurnToAir();
            }
            SoundEngine.PlaySound(SoundID.AchievementComplete);
            HalluEnding.RequestRestore(p);
            DialogueManager.Start(HaluId);
        }
    }

    // [기계의 소망] 그림: 이 폴더의 MachineWish.png (없으면 임시로 바닐라 '나나이트' 그림)
    public class MachineWish : ModItem
    {
        const string Own = "fisola/Content/Hallucination/Restore/MachineWish";
        public override string Texture => ModContent.HasAsset(Own) ? Own : "Terraria/Images/Item_" + ItemID.Nanites;

        public override void SetStaticDefaults() => Item.ResearchUnlockCount = 100;

        public override void SetDefaults()
        {
            Item.width = 24;
            Item.height = 24;
            Item.maxStack = Item.CommonMaxStack;
            Item.rare = ItemRarityID.Purple;
            Item.value = Item.sellPrice(silver: 50);
        }

        public override void ModifyTooltips(List<TooltipLine> tooltips)
        {
            foreach (TooltipLine line in tooltips)
                if (line.Name == "ItemName")
                    line.Text = L.T("item.MachineWish");
            tooltips.Add(new TooltipLine(Mod, "MachineWish0", L.T("tip.machineWish")) { OverrideColor = new Color(150, 230, 255) });
        }
    }

    // [인간의 영혼] 바닐라 영혼(빛의 영혼 등)처럼 공중에 떠 있고 은은히 빛남
    //  그림: 이 폴더의 HumanSoul.png (없으면 임시로 바닐라 '엑토플라즘' 그림)
    public class HumanSoul : ModItem
    {
        const string Own = "fisola/Content/Hallucination/Restore/HumanSoul";
        public override string Texture => ModContent.HasAsset(Own) ? Own : "Terraria/Images/Item_" + ItemID.Ectoplasm;

        public override void SetStaticDefaults()
        {
            Item.ResearchUnlockCount = 100;
            ItemID.Sets.ItemNoGravity[Type] = true;   // 바닥에 떨어져도 둥둥 떠 있음
            ItemID.Sets.ItemIconPulse[Type] = true;   // 인벤토리에서 은은하게 깜빡임
        }

        public override void SetDefaults()
        {
            Item.width = 22;
            Item.height = 22;
            Item.maxStack = Item.CommonMaxStack;
            Item.rare = ItemRarityID.Purple;
            Item.value = Item.sellPrice(silver: 50);
        }

        public override void PostUpdate() => Lighting.AddLight(Item.Center, 0.75f, 0.55f, 0.35f);

        public override Color? GetAlpha(Color lightColor) => new Color(255, 255, 255, 50);

        public override void ModifyTooltips(List<TooltipLine> tooltips)
        {
            foreach (TooltipLine line in tooltips)
                if (line.Name == "ItemName")
                    line.Text = L.T("item.HumanSoul");
            tooltips.Add(new TooltipLine(Mod, "HumanSoul0", L.T("tip.humanSoul")) { OverrideColor = new Color(255, 215, 160) });
        }
    }
    // ================================================================
    //  Boss Checklist에서 보스 목록과 진행도를 받아 '문로드 이후 보스'를 판정
    //   - 문로드의 진행도(바닐라 18.0)보다 큰 진행도로 등록된 '보스'만 해당 (미니보스·이벤트 제외)
    // ================================================================
    public static class BossTier
    {
        public const string BossChecklistName = "BossChecklist";
        const string MoonLordKey = "Terraria MoonLord";

        static Dictionary<int, float> progression;   // NPC 종류 → 진행도
        static Dictionary<int, int[]> groupOf;        // NPC 종류 → 같은 보스 항목의 NPC 종류들 (쌍둥이처럼 여럿인 보스)
        static float moonLord = 18f;
        static bool loaded;

        public static bool Installed => ModLoader.HasMod(BossChecklistName);

        public static void Reset()
        {
            progression = null;
            groupOf = null;
            loaded = false;
        }

        static void Load()
        {
            if (loaded)
                return;
            if (!ModLoader.TryGetMod(BossChecklistName, out Mod bc))
            {
                loaded = true;
                return;
            }

            object result;
            try
            {
                result = bc.Call("GetBossInfoDictionary", ModContent.GetInstance<FisolaMod>(), "2.0");
            }
            catch (Exception)
            {
                return;   // 아직 준비 전이면 다음에 다시 시도
            }
            if (result is not IDictionary all || all.Count == 0)
                return;

            var prog = new Dictionary<int, float>();
            var groups = new Dictionary<int, int[]>();
            float ml = 18f;
            foreach (DictionaryEntry entry in all)
            {
                if (entry.Value is not IDictionary info)
                    continue;
                float p;
                try { p = Convert.ToSingle(info["progression"]); }
                catch (Exception) { continue; }
                if (entry.Key as string == MoonLordKey)
                    ml = p;
                if (!(info["isBoss"] is bool isBoss && isBoss))
                    continue;
                if (info["npcIDs"] is not IEnumerable ids)
                    continue;
                int[] types;
                try { types = ids.Cast<object>().Select(Convert.ToInt32).ToArray(); }
                catch (Exception) { continue; }
                foreach (int t in types)
                {
                    if (!prog.TryGetValue(t, out float old) || p > old)
                    {
                        prog[t] = p;
                        groups[t] = types;
                    }
                }
            }
            progression = prog;
            groupOf = groups;
            moonLord = ml;
            loaded = true;
        }

        // 이 NPC가 문로드 이후의 보스인지
        public static bool IsPostMoonLord(NPC npc)
        {
            Load();
            return progression != null && progression.TryGetValue(npc.type, out float p) && p > moonLord;
        }

        // 같은 보스 항목에 등록된 NPC 종류들 (없으면 null)
        public static int[] GroupOf(int type)
        {
            Load();
            return groupOf != null && groupOf.TryGetValue(type, out int[] g) ? g : null;
        }

        // 여러 몸으로 된 보스(쌍둥이 등)는 마지막 하나가 쓰러질 때만 인정
        public static bool IsLastOfGroup(NPC npc)
        {
            if (groupOf == null || !groupOf.TryGetValue(npc.type, out int[] group))
                return true;
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC o = Main.npc[i];
                if (i == npc.whoAmI || !o.active || o.life <= 0 || !o.boss)
                    continue;
                if (o.realLife >= 0 && (o.realLife == npc.whoAmI || o.realLife == npc.realLife))
                    continue;   // 같은 몸의 마디 (지렁이형 보스)
                if (Array.IndexOf(group, o.type) >= 0)
                    return false;
            }
            return true;
        }
    }

    public class BossTierSystem : ModSystem
    {
        public override void OnWorldLoad() => BossTier.Reset();
    }

    // ================================================================
    //  플레이어마다의 결말 선택 (대화 기록에서 계산해 서버에 알려 줌)
    //   서버는 이 값을 보고 그 플레이어에게 떨어뜨릴 복구 퀘스트 아이템을 고릅니다.
    //   -1 = 아직 고르지 않음, 0 = 슬롭, 1 = 영혼이 없다, 2 = 영혼이 있다, 3 = 숭배
    // ================================================================
    public class HaluChoicePlayer : ModPlayer
    {
        public int Choice = -1;
        public bool GiftActive;   // 선물 퀘스트를 받음 → 두 아이템이 모두 떨어짐

        public const string ChoseIdPrefix = "Halu_Chose";   // + 선택지 번호 (0~3)

        public static int ChoiceOf(Player p)
        {
            DialoguePlayer dp = p.GetModPlayer<DialoguePlayer>();
            for (int i = 0; i < 4; i++)
                if (dp.Seen(ChoseIdPrefix + i)) return i;   // 고른 순간 남긴 기록 (가장 정확)
            if (RestoreQuest.Worship.Picked(p)) return 3;
            if (RestoreQuest.Slop.Picked(p)) return 0;
            if (dp.Seen("Halu_End2")) return 2;
            if (dp.Seen("Halu_End1") || dp.Seen("Halu_ChoseStay")) return 1;
            return -1;
        }

        public override void PostUpdate()
        {
            if (Player.whoAmI == Main.myPlayer)
            {
                Choice = ChoiceOf(Player);
                GiftActive = GiftQuest.Started(Player);
            }
        }

        public override void SyncPlayer(int toWho, int fromWho, bool newPlayer)
        {
            if (Player.whoAmI == Main.myPlayer)   // 접속 직후에는 아직 계산 전일 수 있으므로 보내기 직전에 계산
            {
                Choice = ChoiceOf(Player);
                GiftActive = GiftQuest.Started(Player);
            }
            ModPacket p = FisolaNet.Packet(FisolaNet.PlayerChoice);
            p.Write((byte)Player.whoAmI);
            p.Write((sbyte)Choice);
            p.Write(GiftActive);
            p.Send(toWho, fromWho);
        }

        public override void CopyClientState(ModPlayer targetCopy)
        {
            var t = (HaluChoicePlayer)targetCopy;
            t.Choice = Choice;
            t.GiftActive = GiftActive;
        }

        public override void SendClientChanges(ModPlayer clientPlayer)
        {
            var old = (HaluChoicePlayer)clientPlayer;
            if (old.Choice != Choice || old.GiftActive != GiftActive)
                SyncPlayer(-1, Main.myPlayer, false);
        }

        public static void HandlePacket(BinaryReader reader, int whoAmI)
        {
            int index = reader.ReadByte();
            int choice = reader.ReadSByte();
            bool gift = reader.ReadBoolean();
            if (Main.netMode == NetmodeID.Server)
                index = whoAmI;   // 보낸 사람 자신의 값만 받음
            if (index >= 0 && index < Main.maxPlayers)
            {
                var hp = Main.player[index].GetModPlayer<HaluChoicePlayer>();
                hp.Choice = choice;
                hp.GiftActive = gift;
            }
        }
    }

    // ================================================================
    //  복구 퀘스트 아이템 드롭 (서버 / 싱글)
    //   - Boss Checklist 기준 문로드 이후 보스가 완전히 쓰러질 때
    //   - 그 보스를 한 번이라도 때린 플레이어 중, 결말 선택지를 고른 사람마다
    //   - 숭배를 고른 사람은 [인간의 영혼], 나머지 선택지는 [기계의 소망] 25개 (그 사람만 주울 수 있음)
    //   - 선물 퀘스트 [첫 계단]을 받은 사람은 두 가지 모두 25개씩
    // ================================================================
    public class RestoreItemDrop : GlobalNPC
    {
        public override void OnKill(NPC npc)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient || !BossTier.IsPostMoonLord(npc))
                return;

            int[] group = BossTier.GroupOf(npc.type);
            string key = "bc:" + (group != null && group.Length > 0 ? group[0] : npc.type);
            if (!BossTier.IsLastOfGroup(npc))
            {
                BossCredit.Merge(key, npc);   // 쌍둥이처럼 다른 몸이 남아 있음
                return;
            }
            bool[] who = BossCredit.Collect(key, npc, group);
            bool anyone = BossCredit.AnyOf(who);

            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player p = Main.player[i];
                if (!p.active)
                    continue;
                if (anyone ? !who[i] : !(Main.netMode == NetmodeID.SinglePlayer && i == Main.myPlayer))
                    continue;
                bool single = Main.netMode == NetmodeID.SinglePlayer;
                int choice = single ? HaluChoicePlayer.ChoiceOf(p) : p.GetModPlayer<HaluChoicePlayer>().Choice;
                bool gift = single ? GiftQuest.Started(p) : p.GetModPlayer<HaluChoicePlayer>().GiftActive;
                if (gift)
                {
                    // 선물 퀘스트를 받은 뒤: 두 아이템 모두
                    Give(npc, i, ModContent.ItemType<HumanSoul>(), RestoreQuest.DropAmount);
                    Give(npc, i, ModContent.ItemType<MachineWish>(), RestoreQuest.DropAmount);
                    continue;
                }
                if (choice < 0)
                    continue;
                int type = choice == RestoreQuest.Worship.Choice ? ModContent.ItemType<HumanSoul>() : ModContent.ItemType<MachineWish>();
                Give(npc, i, type, RestoreQuest.DropAmount);
            }
        }

        // 보스 가방처럼 그 플레이어에게만 보이는 아이템으로 떨어뜨림
        static void Give(NPC npc, int player, int type, int stack)
        {
            Rectangle at = Main.player[player].Hitbox;
            if (Main.netMode == NetmodeID.SinglePlayer)
            {
                Item.NewItem(npc.GetSource_Loot(), at.X, at.Y, at.Width, at.Height, type, stack);
                return;
            }
            int idx = Item.NewItem(npc.GetSource_Loot(), at.X, at.Y, at.Width, at.Height, type, stack, noBroadcast: true);
            Main.timeItemSlotCannotBeReusedFor[idx] = 54000;
            NetMessage.SendData(MessageID.InstancedItem, player, -1, null, idx);
            Main.item[idx].active = false;
        }
    }
}