using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarmPlus
{
    /// <summary>
    /// 養豚場を元にした設備の一覧（牛舎・養鮫場・蜘蛛のケージ…）。
    /// どれも中身は養豚場と同じ仕組み（仲間の飼育で育ち、育つたびに豚が生まれる）で、
    /// 豚が生まれる瞬間に、その設備で決めた物に置きかえて収穫箱へ入れる。
    /// </summary>
    internal sealed class FarmDef
    {
        public string Key, Ja, En, TipsJa, TipsEn;
        /// <summary>中で動く動物（キャラ番号）。複数なら順番に並べて表示し、出てくる物はそのうち1匹をランダムに選んで決める</summary>
        public int[] Animals;
        /// <summary>ゲームが5回に1回出す上位種（ポーク）のときに使う動物（牛舎のピンクミルキーなど）。-1 = なし</summary>
        public int RareAnimal = -1;
        /// <summary>作り方：養豚場の材料のブタを、これに置きかえる（数 0 = ブタと同じ数）</summary>
        public string RecipeKey; public int RecipeCount;
        /// <summary>
        /// 出てくる物。null なら、動物を解体したときに出る物そのまま（牛舎・養鮫場）。
        /// 指定したときは、この物だけを出す。数は動物を解体したときの数（その動物が落とさない物なら 1〜2 個）
        /// </summary>
        public string[] Main;
        /// <summary>レアドロップ：ゲームが5回に1回出す上位種（ポーク）のときに、追加で1個</summary>
        public string Rare;
        /// <summary>アイコンの元にするアイテム（無ければ動物の姿を写す）</summary>
        public string IconItem;
        /// <summary>養鮫場のように、柵などを石のプールに替える</summary>
        public bool Pond;
        /// <summary>作れる作業台：このアイテムを作れる作業台に置く（null = 養豚場と同じ作業台）</summary>
        public string BenchProduct;
        /// <summary>作業台の名前（クラフト画面の名前に含まれる文字。例 "翼の作業台"）。BenchProduct より優先</summary>
        public string BenchName;
        /// <summary>床・柵・草・樽・飾り・動物の並びの指定（Decor.cs）。null = 養豚場のまま</summary>
        public Look Look;

        public ItemData Item;

        /// <summary>1回ぶん（豚が count 匹生まれたぶん）の出てくる物</summary>
        public List<KeyValuePair<ItemData, int>> Produce(bool rare, int count, out int animal)
        {
            if (Main == null)
            {
                animal = rare && RareAnimal >= 0 ? RareAnimal : Animals[UnityEngine.Random.Range(0, Animals.Length)];
                return HarvestBox.Drops(animal, count);
            }
            animal = Animals[UnityEngine.Random.Range(0, Animals.Length)];
            var r = new List<KeyValuePair<ItemData, int>>();
            var natural = HarvestBox.Drops(animal, 1);
            var im = Plugin.MN.itemMN;
            foreach (var key in Main)
            {
                var it = im.FindItem(key);
                if (it == null) { Plugin.Log.LogWarning($"farm {Key}: item {key} not found"); continue; }
                int n = 0;
                foreach (var kv in natural) if (kv.Key == it) n += kv.Value;
                int total = 0;
                for (int i = 0; i < count; i++) total += n > 0 ? n : UnityEngine.Random.Range(1, 3);
                r.Add(new KeyValuePair<ItemData, int>(it, total));
            }
            if (rare && !string.IsNullOrEmpty(Rare))
            {
                var it = im.FindItem(Rare);
                if (it != null) r.Add(new KeyValuePair<ItemData, int>(it, count));
            }
            return r;
        }
    }

    internal static class Farms
    {
        internal static readonly FarmDef Cow = new FarmDef
        {
            Key = "fp_breed_cow_01", Ja = "牛舎", En = "Cow Barn",
            TipsJa = "仲間に飼育の仕事をさせると牛（ミルキー）が育ち、解体した高級牛肉や皮を近くの収穫箱に入れる。",
            TipsEn = "Companions on the Breeding job raise Milky cows; the meat and hides go to a nearby Harvest Box.",
            Animals = new[] { 62 }, RareAnimal = 63, RecipeKey = "animal_milkcow_01", RecipeCount = 0, IconItem = "animal_milkcow_01",
        };
        internal static readonly FarmDef Shark = new FarmDef
        {
            Key = "fp_breed_shark_01", Ja = "養鮫場", En = "Shark Farm",
            TipsJa = "仲間に飼育の仕事をさせるとサメが育ち、解体した白身魚・赤身魚を近くの収穫箱に入れる。",
            TipsEn = "Companions on the Breeding job raise sharks; the white and red fish go to a nearby Harvest Box.",
            Animals = new[] { 70 }, RecipeKey = "fish_meat_02", RecipeCount = 10, Pond = true,
        };

        internal static readonly FarmDef[] All =
        {
            Cow, Shark,
            new FarmDef
            {
                Key = "fp_breed_spider_01", BenchName = "蜘蛛の作業台", Ja = "蜘蛛のケージ", En = "Spider Cage",
                TipsJa = "仲間に飼育の仕事をさせるとクモが育ち、蜘蛛の巣を近くの収穫箱に入れる。ときどき蜘蛛の皮も取れる。",
                TipsEn = "Companions on the Breeding job raise spiders for cobwebs. Sometimes you also get spider skin.",
                Animals = new[] { 30 }, RecipeKey = "animal_spider_02", RecipeCount = 0, IconItem = "animal_spider_02",
                Main = new[] { "cobweb_01" }, Rare = "skin_spider_01",
                Look = new Look
                {
                    Ground = new[] { "layer:forest" },
                    NoFence = true,
                    Barrel = new[] { "item:hallo_cobweb_01", "icon:cobweb_01" }, BarrelH = 1.3f,
                    Extra = new[] { "bg:go=stage_cave01:web,thread,silk,ito,kumo", "bg:name=蜘蛛:web,thread,silk,ito,kumo", "item:hallo_cobweb_01" }, ExtraH = 1.0f,
                },
            },
            new FarmDef
            {
                Key = "fp_breed_cave_01", Ja = "洞窟の養殖所", En = "Cave Farm",
                TipsJa = "仲間に飼育の仕事をさせるとアングラーとコウモリが育ち、紫の鉱石と骨を近くの収穫箱に入れる。ときどきヘビの皮も取れる。",
                TipsEn = "Companions on the Breeding job raise anglers and bats for purple ore and bones. Sometimes you also get snake skin.",
                Animals = new[] { 31, 22 }, RecipeKey = "ore_purple_01", RecipeCount = 10,
                Main = new[] { "ore_purple_01", "bone_01" }, Rare = "skin_snake_01",
                Look = new Look
                {
                    Ground = new[] { "stage:go=stage_mineUG01", "stage:name=鉱山地下" }, GroundBright = 1.4f,
                    NoFence = true, NoWeed = true,
                },
            },
            new FarmDef
            {
                Key = "fp_breed_chaos_01", BenchName = "混沌の作業台", Ja = "混沌洞窟の養殖所", En = "Chaos Cave Farm",
                TipsJa = "仲間に飼育の仕事をさせるとモグルとコラプトリザードが育ち、紫の鉱石とモグラの爪を近くの収穫箱に入れる。ときどきゴリラの毛皮も取れる。",
                TipsEn = "Companions on the Breeding job raise mogles and corrupt lizards for purple ore and mole claws. Sometimes you also get gorilla fur.",
                Animals = new[] { 155, 156 }, RecipeKey = "claw_01", RecipeCount = 5,
                Main = new[] { "ore_purple_01", "claw_01" }, Rare = "skin_gorilla_01",
                Look = new Look
                {
                    Ground = new[] { "stage:go=stage_cave_corrupt", "stage:npc=155,156", "stage:name=混沌" },
                    NoFence = true,
                    Weed = new[] { "bg:go=stage_darkhole_01:vine_03", "bg:go=stage_cave_corrupt:root_01", "item:deco_weed_03" }, WeedH = 1.5f,
                    Barrel = new[] { "bg:go=stage_cave_corrupt:ore_chaos_01", "item:ore_chaos_01", "icon:ore_chaos_01" }, BarrelH = 1.0f,
                },
            },
            new FarmDef
            {
                Key = "fp_breed_mountain_01", BenchName = "翼の作業台", Ja = "山の養殖所", En = "Mountain Farm",
                TipsJa = "仲間に飼育の仕事をさせるとカメが育ち、カメの甲羅と生肉を近くの収穫箱に入れる。ときどき白虎の毛皮も取れる。",
                TipsEn = "Companions on the Breeding job raise turtles for turtle shells and raw meat. Sometimes you also get white tiger fur.",
                Animals = new[] { 79 }, RecipeKey = "animal_turtle_01", RecipeCount = 0,
                Main = new[] { "shell_turtle_01", "food_meat_01" }, Rare = "skin_whitetiger_01",
                Look = new Look
                {
                    Ground = new[] { "stage:go=stage_mountain_01", "stage:name=山の洞窟" },
                    NoFence = true,
                    Weed = new[] { "item:res_flower_blue_01", "icon:flower_blue_01" }, WeedH = 1.0f,
                },
            },
            new FarmDef
            {
                Key = "fp_breed_sandworm_01", BenchName = "砂の作業台", Ja = "サンドワーム牧場", En = "Sandworm Ranch",
                TipsJa = "仲間に飼育の仕事をさせるとサンドワームが育ち、謎の液体を近くの収穫箱に入れる。",
                TipsEn = "Companions on the Breeding job raise sandworms for mysterious liquid.",
                Animals = new[] { 37 }, RecipeKey = "liquid_01", RecipeCount = 5,
                Main = new[] { "liquid_01" },
                Look = new Look
                {
                    Ground = new[] { "layer:desert" },
                    NoBarrel = true,
                    Weed = new[] { "item:res_cactus", "item:deco_cactus_01", "icon:cactus_01" }, WeedH = 1.3f,
                    AnimalScale = 0.7f,
                },
            },
            new FarmDef
            {
                Key = "fp_breed_titanium_01", BenchName = "キャシー", Ja = "チタニウム抽出機", En = "Titanium Extractor",
                TipsJa = "仲間に飼育の仕事をさせると試作タイプA・B・Cが作られ、チタニウムを近くの収穫箱に入れる。",
                TipsEn = "Companions on the Breeding job build Type-A / B / C prototypes, which give titanium.",
                Animals = new[] { 85, 86, 87 }, RecipeKey = "titanium_01", RecipeCount = 10,
                Main = new[] { "titanium_01" },
                Look = new Look
                {
                    Ground = new[] { "itemfloor:platform_03", "floor:go=stage_labo01:labo_01_floor" },
                    NoFence = true, NoWeed = true,
                    Barrel = new[] { "item:machine_recycle_01" }, BarrelH = 1.5f,
                    // 手前に C・B、奥に A を2体
                    Slots = new[] { new Slot(87, -0.45f, -0.55f), new Slot(86, 0.45f, -0.55f), new Slot(85, -0.45f, 0.3f), new Slot(85, 0.45f, 0.3f) },
                },
            },
            new FarmDef
            {
                Key = "fp_breed_native_01", Ja = "原住民の養殖所", En = "Native Farm",
                TipsJa = "仲間に飼育の仕事をさせると大人の原住民が育ち、重ねて持てる原住民の腕・脚・頭と血肉を近くの収穫箱に入れる。",
                TipsEn = "Companions on the Breeding job raise adult natives; stackable native arms, legs, heads and blood meat go to a nearby Harvest Box.",
                Animals = new[] { 10, 15 }, RecipeKey = "food_flesh_01", RecipeCount = 10,
                Main = new[] { Synth.ArmKey, Synth.LegKey, Synth.HeadKey, "food_flesh_01" },
                BenchProduct = "cloth_109",   // 肉の作業台（付け乳を作れる作業台）
                Look = new Look
                {
                    HideAnimals = new[] { 1 },   // 2 匹目（豚の置き場所が斜めで、宙に浮いて見える）を消す
                    AnimName = "A_idle",         // 基本は立った待機の動き
                    AnimPerIndex = new[] { null, null, null, "A_dead_idle" },   // 4 匹目（女原住民）は横たわる動き
                    FaceAnim = "Face_rut",       // 媚薬・指輪を付けたときの表情
                },
            },
        };

        private static Dictionary<string, FarmDef> byKey;
        internal static FarmDef ByKey(string key)
        {
            if (key == null) return null;
            if (byKey == null) { byKey = new Dictionary<string, FarmDef>(); foreach (var f in All) byKey[f.Key] = f; }
            return byKey.TryGetValue(key, out var d) ? d : null;
        }

        /// <summary>養豚場の切り替えボタン（豚／牛／鮫）の牛・鮫</summary>
        internal static FarmDef ByMode(string mode) => mode == "Cow" ? Cow : mode == "Shark" ? Shark : null;
    }
}
