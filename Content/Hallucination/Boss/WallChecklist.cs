using System;
using System.Collections.Generic;
using Terraria.ModLoader;
using fisola.Content.Hallucination.Ouro;
using fisola.Content.Hallucination.Sea;

namespace fisola.Content.Hallucination.Boss
{
    // ================================================================
    //  보스 체크리스트에 [시대의 벽], [우로보로스], [아스모데이우스], [알트린데]를 등록
    //   - 문로드(18) 뒤. 칼라미티가 있으면 프로비던스(19) → 이 보스들 → 디오갓의 부하 셋(19.6~) 순서
    //   - 등록되면 체크리스트가 문로드 이후 보스로 인식 → 복구 퀘스트 아이템도 떨어짐
    //   - 보스 체크리스트가 없으면 아무 일도 하지 않음
    // ================================================================
    public class WallChecklist : ModSystem
    {
        public const float WallProgression = 19.1f, OuroProgression = 19.2f, AsmoProgression = 19.3f, AltProgression = 19.4f;

        public override void PostSetupContent()
        {
            if (!ModLoader.TryGetMod("BossChecklist", out Mod bc))
                return;
            Log(bc, nameof(WallOfEra), WallProgression, () => HalluEnding.WallDowned,
                ModContent.NPCType<WallOfEra>(), ModContent.ItemType<SlopSummon>(), ModContent.ItemType<EraCore>());
            Log(bc, nameof(Ouroboros), OuroProgression, () => OuroWorld.Downed,
                ModContent.NPCType<Ouroboros>(), ModContent.ItemType<VoidCall>(), ModContent.ItemType<OuroRing>());
            Log(bc, nameof(AsmodeiusBoss), AsmoProgression, () => SeaWorld.AsmoDowned,
                ModContent.NPCType<AsmodeiusBoss>(), ModContent.ItemType<SunkenBell>(), ModContent.ItemType<DespairTear>());
            Log(bc, nameof(AltlindeBoss), AltProgression, () => SeaWorld.AltDowned,
                ModContent.NPCType<AltlindeBoss>(), ModContent.ItemType<UndyingEmber>(), ModContent.ItemType<PassionTooth>());
        }

        void Log(Mod bc, string name, float progression, Func<bool> downed, int npc, int summonItem, int collectible)
        {
            try
            {
                bc.Call("LogBoss", Mod, name, progression, downed, npc, new Dictionary<string, object>
                {
                    ["spawnItems"] = summonItem,
                    ["collectibles"] = new List<int> { collectible },
                    ["spawnInfo"] = Mod.GetLocalization($"BossChecklist.{name}.SpawnInfo"),
                });
            }
            catch (Exception e)
            {
                Mod.Logger.Warn($"Boss Checklist registration failed ({name}): " + e.Message);
            }
        }
    }
}
