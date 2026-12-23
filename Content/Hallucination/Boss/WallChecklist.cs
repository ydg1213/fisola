using System;
using System.Collections.Generic;
using Terraria.ModLoader;

namespace fisola.Content.Hallucination.Boss
{
    // ================================================================
    //  보스 체크리스트에 [시대의 벽]을 등록
    //   - 문로드(18) 바로 뒤, 칼라미티 프로비던스(19) 앞 자리
    //   - 등록되면 체크리스트가 문로드 이후 보스로 인식 → 복구 퀘스트 아이템도 떨어짐
    //   - 보스 체크리스트가 없으면 아무 일도 하지 않음
    // ================================================================
    public class WallChecklist : ModSystem
    {
        public const float Progression = 18.9f;

        public override void PostSetupContent()
        {
            if (!ModLoader.TryGetMod("BossChecklist", out Mod bc))
                return;
            try
            {
                bc.Call(
                    "LogBoss",
                    Mod,
                    nameof(WallOfEra),
                    Progression,
                    (Func<bool>)(() => HalluEnding.WallDowned),
                    ModContent.NPCType<WallOfEra>(),
                    new Dictionary<string, object>
                    {
                        ["spawnItems"] = ModContent.ItemType<SlopSummon>(),
                        ["collectibles"] = new List<int> { ModContent.ItemType<EraCore>() },
                        ["spawnInfo"] = Mod.GetLocalization("BossChecklist.WallOfEra.SpawnInfo"),
                    });
            }
            catch (Exception e)
            {
                Mod.Logger.Warn("Boss Checklist registration failed: " + e.Message);
            }
        }
    }
}
