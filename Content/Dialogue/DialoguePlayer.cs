using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Microsoft.Xna.Framework;

namespace fisola.Content.Dialogue
{
    public class DialoguePlayer : ModPlayer
    {
        private HashSet<string> seen = new HashSet<string>();

        public bool Seen(string id) => seen.Contains(id);
        public void MarkSeen(string id) => seen.Add(id);
        public static Vector2 MouseWorld;

        public override void PostUpdate()
        {
            if (Player.whoAmI == Main.myPlayer)
                MouseWorld = Main.MouseWorld;
        }

        // 대화 중에는 이동, 점프, 공격을 막음 (스페이스바가 점프로 먹히는 것도 방지)
        public override void SetControls()
        {
            if (Player.whoAmI != Main.myPlayer || !DialogueManager.InputBlocked)
                return;

            Player.controlLeft = false;
            Player.controlRight = false;
            Player.controlUp = false;
            Player.controlDown = false;
            Player.controlJump = false;
            Player.controlUseItem = false;
            Player.controlUseTile = false;
            Player.controlThrow = false;
        }

        public override void SaveData(TagCompound tag)
        {
            tag["seenDialogues"] = seen.ToList();
        }

        public override void LoadData(TagCompound tag)
        {
            seen = new HashSet<string>(tag.GetList<string>("seenDialogues"));
        }
    }
}