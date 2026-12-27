using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace FarmPlus
{
    /// <summary>
    /// Farm Plus（農業畜産プラス）
    ///  - 植木鉢：仲間が収穫するとき、作物にするかその品種の種にするかを植木鉢ごとに選べる
    ///  - 養豚場：できた豚・ポークを自動で肉にして、近くの収穫箱に入れる。養豚場ごとに 豚／牛／鮫 を選べる
    ///  - ベアトラップ：飼育の仕事の仲間が獲物のかかった罠へ行き、1回の仕事で1つ解体して近くの収穫箱に入れる
    /// </summary>
    [BepInPlugin(GUID, NAME, VERSION)]
    public class Plugin : BaseUnityPlugin
    {
        public const string GUID = "daihyo.madisland.farmplus";
        public const string NAME = "Farm Plus";
        public const string VERSION = "0.10.1";

        internal static ManualLogSource Log;
        internal static ConfigEntry<string> HarvestMode;
        internal static ConfigEntry<bool> PigFarm, BearTrap, CageTrap;
        internal static ConfigEntry<float> Range, TrapRange, TrapCheckSeconds;
        internal static ConfigEntry<int> FarmBenchID;
        internal static ConfigEntry<bool> DumpArt, DumpStage, KeepFences, SynthParts, BiomeRewards;
        internal static ConfigEntry<float> AnimalScaleMax, PoolScale, FarmRate;

        private static ManagersScript mn;
        internal static ManagersScript MN
        {
            get
            {
                if (mn == null) mn = FindObjectOfType<ManagersScript>();
                return mn;
            }
        }

        private void Awake()
        {
            Log = Logger;
            HarvestMode = Config.Bind("Planter", "HarvestDefault", "Crop", new ConfigDescription(
                "Default for planters you have not set with the in-game button: what companions put in the Harvest Box when they harvest a planter. Crop = the crop (vanilla) / Seed = the seed of that crop / Both = alternately\n" +
                "プランターの画面のボタンでまだ設定していないプランターの初期値：仲間がプランターを収穫したとき収穫箱に入れるもの。Crop = 作物（元のまま） / Seed = その品種の種 / Both = 交互に",
                new AcceptableValueList<string>("Crop", "Seed", "Both")));
            PigFarm = Config.Bind("Livestock", "PigFarmToMeat", true,
                "Pig Farm: turn new Pigs / Pork into meat and put it in a nearby Harvest Box\n養豚場：生まれた豚・ポークを肉にして、近くの収穫箱に入れる");
            BearTrap = Config.Bind("Livestock", "BearTrapButcher", true,
                "Bear Trap: a companion with the Breeding job walks to a trap with a catch and butchers it (one trap per job); the drops go to a nearby Harvest Box\nベアトラップ：飼育の仕事の仲間が、獲物のかかった罠へ行って解体し（1回の仕事で罠1つ）、近くの収穫箱に入れる");
            CageTrap = Config.Bind("Livestock", "CageTrap", true,
                "Cage Trap: same as above for the Cage Trap\nケージトラップ：上と同じことをケージトラップでもする");
            Range = Config.Bind("Livestock", "HarvestBoxRange", 20f,
                "How far (distance) to look for a Harvest Box\n収穫箱を探す距離");
            TrapRange = Config.Bind("Livestock", "TrapRange", 30f,
                "How far a companion with the Breeding job will go to a trap (the game itself only looks 10 away for work places)\n飼育の仲間が罠まで出かける距離（ゲームは仕事場を10の距離までしか探さない）");
            TrapCheckSeconds = Config.Bind("Livestock", "TrapCheckSeconds", 10f,
                "How often (real seconds) newly placed traps are looked for\n新しく置いた罠を何秒（実時間）ごとに探すか");

            FarmBenchID = Config.Bind("Livestock", "FarmBenchCraftID", -1,
                "Craft screen number where the Cow Barn and Shark Farm can be made (-1 = the same workbench as the Pig Farm)\n牛舎・養鮫場を作れるクラフト画面の番号（-1 = 養豚場と同じ作業台）");
            AnimalScaleMax = Config.Bind("Livestock", "AnimalScaleMax", 1.5f,
                "Cow Barn / Shark Farm: the animals inside are sized by their real size compared with a pig, but never larger than this many times a pig\n牛舎・養鮫場：中の動物は豚との本来の大きさの比で表示するが、豚のこの倍より大きくはしない");
            PoolScale = Config.Bind("Livestock", "SharkPoolScale", 1.0f,
                "Shark Farm: size of the stone pool compared with the farm ground (1 = same width)\n養鮫場：石のプールの大きさ（地面と同じ幅 = 1）");
            DumpArt = Config.Bind("Debug", "DumpArt", false,
                "Debug: write how the Pig Farm / Cow Barn / Shark Farm look is built (parts list and PNG images) to BepInEx\\plugins\\FarmPlus\\art_dump\n調査用：養豚場・牛舎・養鮫場の見た目の作り（部品の一覧と絵のPNG）を BepInEx\\plugins\\FarmPlus\\art_dump に書き出す");
            KeepFences = Config.Bind("Livestock", "KeepFences", false,
                "Spider Cage / cave farms / Titanium Extractor: keep the wooden fences instead of removing them\n蜘蛛のケージ・洞窟系の養殖所・チタニウム抽出機：木の柵を消さずに残す");
            SynthParts = Config.Bind("Crafting", "SyntheticParts", true,
                "Add Artificial Breast / Artificial Tube (made from blood meat + fish oil at the meat workbench) and let every recipe that uses a breast or tube also be made with them\n人工乳房・人工の管（肉の作業台で血肉＋魚油から作る）を追加し、乳房・管を使う作り方を人工素材でも作れるようにする");
            DumpStage = Config.Bind("Debug", "DumpStage", false,
                "Debug: write the list of stages, ground textures and stage decoration sprites to BepInEx\\plugins\\FarmPlus\\art_dump\\stage_dump.txt (once per start)\n調査用：ステージ・地面の模様・ステージの飾りの絵の一覧を BepInEx\\plugins\\FarmPlus\\art_dump\\stage_dump.txt に書き出す（起動ごとに1回）");
            FarmRate = Config.Bind("Livestock", "FarmOutputRate", 1.0f, new ConfigDescription(
                "Output of the farms added by this MOD (Cow Barn ... Native Farm), as a multiple of the Pig Farm. 1.5 = 1.5 times on average (the game's Pig Farm itself is not changed)\n" +
                "このMODで追加した養殖所（牛舎〜原住民の養殖所）の生産量の倍率。1.5 = 平均で1.5倍（ゲームの養豚場そのものは変わらない）",
                new AcceptableValueRange<float>(0f, 10f)));
            BiomeRewards = Config.Bind("Workplace", "BiomeRewards", true,
                "Beach lumber yard also gives Coconut, chaos-ground gathering also gives Chaos Vine (same odds as the desert cactus: about 15%)\nビーチの伐採場でヤシの実、混沌の地面の採取場で混沌のツルも出る（砂漠のサボテンと同じ約15%）");
            var h = new Harmony(GUID);
            h.PatchAll(typeof(BiomeReward));
            h.PatchAll(typeof(Planters));
            FishTrap.Plugin.Init(Config, h);   // 魚取り・改／極（元 Fish Trap Plus）
            h.PatchAll(typeof(Items));
            h.PatchAll(typeof(Synth));
            h.PatchAll(typeof(ChestPatch));
            h.PatchAll(typeof(PlanterContext));
            h.PatchAll(typeof(TrapAvailable));
            h.PatchAll(typeof(TrapFind));
            h.PatchAll(typeof(TrapResult));
            gameObject.AddComponent<TrapWork>();
            gameObject.AddComponent<PlanterButton>();
            gameObject.AddComponent<FarmProbe>();
            gameObject.AddComponent<IconWorker>();
            Log.LogInfo($"{NAME} {VERSION} loaded");
        }
    }
}
