using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Terraria;
using fisola.Content.Locale;
using Terraria.DataStructures;
using Terraria.GameInput;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace fisola.Content.Hud
{
    // HUD가 열려 있는 동안의 플레이어 상태(조작 정지, 무적)와 먹이주기 기록을 담당합니다
    public class FeedHudPlayer : ModPlayer
    {
        public bool HudOpen;

        private int lockedSlot;                                    // HUD를 연 순간 손에 든 슬롯 (핫바 전환 방지용)
        private readonly int[] fed = new int[FeedFoods.All.Length]; // 음식별로 먹인 개수

        // ===== 먹이주기 기록 =====
        public int GetFed(int foodIndex) => fed[foodIndex];

        public int TotalFed
        {
            get
            {
                int sum = 0;
                for (int i = 0; i < fed.Length; i++)
                    sum += fed[i];
                return sum;
            }
        }

        // 현재 공격력 증가율 (0.1 = 10%)
        public float DamageBonus => TotalFed * FeedFoods.BonusPerFeed;

        // 인벤토리에서 1개를 소모하고 기록을 올립니다. 성공하면 true
        public bool TryFeed(int foodIndex)
        {
            if (foodIndex < 0 || foodIndex >= fed.Length)
                return false;
            if (fed[foodIndex] >= FeedFoods.MaxPerFood)
                return false;
            if (!Player.ConsumeItem(FeedFoods.All[foodIndex].ItemType))
                return false;

            fed[foodIndex]++;
            return true;
        }

        // ===== HUD 열기/닫기 =====
        public void SetHud(bool open)
        {
            if (open == HudOpen)
                return;
            if (open && (Player.dead || Player.ghost))
                return;
            if (open && BossFight)
            {
                // 보스전 중에는 열 수 없음 (싱글·멀티 공통)
                if (Player.whoAmI == Main.myPlayer)
                    FText.Chat(L.T("hud.bossLocked"), new Color(255, 150, 120));
                return;
            }

            HudOpen = open;

            if (open)
            {
                lockedSlot = Player.selectedItem;
                Main.playerInventory = false;
                FeedHudSystem.OnOpen();
            }
            else
            {
                FeedHudSystem.OnClose();
            }
        }

        bool typing;           // 지난 프레임에 채팅·표지판·전체 지도가 열려 있었는지 (그걸 닫은 ESC로 HUD까지 닫히지 않게)
        bool holdInventory;    // HUD를 닫은 ESC에서 손을 뗄 때까지 인벤토리가 열리지 않게

        static bool Typing => Main.drawingPlayerChat || Main.editSign || Main.mapFullscreen;

        // ESC를 방금 눌렀는지. 인벤토리 키를 다른 키나 게임패드로 바꿨다면 그 키도 같이 봄
        static bool ClosePressed()
        {
            if (Main.keyState.IsKeyDown(Keys.Escape))
                return !Main.oldKeyState.IsKeyDown(Keys.Escape);
            return PlayerInput.Triggers.JustPressed.Inventory;
        }

        public override void ProcessTriggers(TriggersSet triggersSet)
        {
            if (HudOpen && !Typing && !typing && ClosePressed())
            {
                holdInventory = true;
                SetHud(false);
                return;
            }

            ModKeybind key = FeedHudSystem.ToggleKey;
            if (key == null || !key.JustPressed)
                return;
            if (Main.drawingPlayerChat || Main.editSign)
                return;

            SetHud(!HudOpen); // 같은 키로 열고 닫기
        }

        // 살아 있는 보스가 있는지 (바닐라가 매 프레임 계산하는 값)
        static bool BossFight => Main.CurrentFrameFlags.AnyActiveBossNPC;

        // 열려 있는 동안 보스가 나타나면 바로 닫음
        public override void PreUpdate()
        {
            if (HudOpen && Player.whoAmI == Main.myPlayer && BossFight)
                SetHud(false);
        }

        public override void OnEnterWorld()
        {
            HudOpen = false;
            FeedHudSystem.OnClose();
        }

        // ===== 조작 정지 =====
        public override void SetControls()
        {
            if (Player.whoAmI == Main.myPlayer)
                typing = Typing;
            if (holdInventory)
            {
                holdInventory = PlayerInput.Triggers.Current.Inventory || Main.keyState.IsKeyDown(Keys.Escape);
                Player.controlInv = false;
            }
            if (!HudOpen)
                return;

            Player.controlLeft = false;
            Player.controlRight = false;
            Player.controlUp = false;
            Player.controlDown = false;
            Player.controlJump = false;
            Player.controlUseItem = false;
            Player.controlUseTile = false;
            Player.controlThrow = false;
            Player.controlHook = false;
            Player.controlMount = false;
            Player.controlSmart = false;
            Player.controlTorch = false;
            Player.controlInv = false;
            Player.controlQuickHeal = false;
            Player.controlQuickMana = false;
        }

        public override void PostUpdate()
        {
            if (!HudOpen)
                return;

            if (Player.dead)
            {
                SetHud(false);
                return;
            }

            Player.selectedItem = lockedSlot;     // 숫자키/휠로 아이템이 바뀌지 않게
            Player.itemAnimation = 0;             // 휘두르던 공격 중단
            Player.itemTime = 0;
            Player.breath = Player.breathMax;     // 물속에서도 숨이 줄지 않게
            Main.playerInventory = false;
        }

        // ===== 무적 =====
        public override bool ImmuneTo(PlayerDeathReason damageSource, int cooldownCounter, bool dodgeable)
        {
            return HudOpen;
        }

        public override bool CanBeHitByNPC(NPC npc, ref int cooldownSlot)
        {
            return !HudOpen;
        }

        public override bool CanBeHitByProjectile(Projectile proj)
        {
            return !HudOpen;
        }

        // 독/화염 같은 지속 피해도 막음
        public override void UpdateBadLifeRegen()
        {
            if (HudOpen && Player.lifeRegen < 0)
                Player.lifeRegen = 0;
        }

        // ===== 먹이로 얻은 공격력 증가 =====
        public override void PostUpdateEquips()
        {
            float bonus = DamageBonus;
            if (bonus > 0f)
                Player.GetDamage(DamageClass.Generic) += bonus;
        }

        // ===== 저장 / 불러오기 =====
        public override void SaveData(TagCompound tag)
        {
            var keys = new List<string>();
            var counts = new List<int>();
            for (int i = 0; i < fed.Length; i++)
            {
                keys.Add(FeedFoods.All[i].Key);
                counts.Add(fed[i]);
            }
            tag["fedKeys"] = keys;
            tag["fedCounts"] = counts;
        }

        public override void LoadData(TagCompound tag)
        {
            Array.Clear(fed, 0, fed.Length);

            IList<string> keys = tag.GetList<string>("fedKeys");
            IList<int> counts = tag.GetList<int>("fedCounts");
            for (int i = 0; i < keys.Count && i < counts.Count; i++)
            {
                int index = Array.FindIndex(FeedFoods.All, f => f.Key == keys[i]);
                if (index >= 0)
                    fed[index] = Math.Clamp(counts[i], 0, FeedFoods.MaxPerFood);
            }
        }
    }
}
