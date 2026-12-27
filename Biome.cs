using HarmonyLib;

namespace FarmPlus
{
    /// <summary>
    /// 作業場の報酬にバイオームの品を足す。確率はゲームの砂漠の伐採場（サボテン）と同じ：
    /// 当たり2段目・3段目（12% + 3% = 約15%）
    ///  - ビーチの伐採場 → ヤシの実
    ///  - 混沌の地面の採取場 → 混沌のツル
    /// </summary>
    [HarmonyPatch(typeof(NPCManager), nameof(NPCManager.WorkReward))]
    internal static class BiomeReward
    {
        static void Postfix(NPCMove.WorkType workType, WorkPlace workPlace, int rarity,
                            ref ItemData __result, ManagersScript ___mn)
        {
            if (!Plugin.BiomeRewards.Value || workPlace == null || ___mn == null || rarity < 2) return;
            string key = null;
            var biome = ___mn.gameMN.GetGroundBiome(workPlace.stageID, workPlace.groundID);
            if (workType == NPCMove.WorkType.Wood && biome == GameManager.GroundBiome.Beach)
                key = "food_coconut_01";
            else if (workType == NPCMove.WorkType.Harvest && biome == GameManager.GroundBiome.Corrupt)
                key = "vine_02";
            if (key == null) return;
            var item = ___mn.itemMN.FindItem(key);
            if (item != null) __result = item;
        }
    }
}
