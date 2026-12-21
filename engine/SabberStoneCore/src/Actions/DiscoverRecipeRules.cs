using System;
using System.Collections.Generic;
using System.Text.Json;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// 发现配方声明面：卡在自己的文件里报语义 kind，过滤 spec 全在目录 discover-recipes.json
    /// （Loader.Catalogs 按名取，随程序集嵌入），引擎源码零卡牌 id。目录是 kind→spec 的对象：
    /// 键按名读取、行序无语义（谁读：本文件装载一次 + Declare/RecipeOf 两个读点）。
    /// spec 的格子（type/race/keyword/classMode/costParam）在装载时逐格校验，未知格子值当场抛——
    /// 转录错误不进对局。口径同 OfflinePoolFilter.Discover 工厂（Standard、ControllerAndNeutral、
    /// discoverFallback 开）；从牌库/敌方手牌一类区域来源的发现走 DiscoverEntitySource 构造，不经本面。
    /// 现役发现卡各自手写 OfflinePoolFilter.Discover，不动；本面给之后实现的发现卡按目录声明配方。
    /// </summary>
    public static class DiscoverRecipeRules
    {
        // 已知 kind 清单：目录的键必须与这里逐名一致，任一侧多出或缺失都在装载时抛（目录不许静默漂移）。
        private static readonly string[] KnownKinds =
        {
            "spells", "secrets", "beasts", "dragons", "demons", "mechs", "weapons",
            "other-class-spells", "any-class-weapons", "exact-cost-minions", "cost-capped-spells",
            "deathrattle-minions"
        };

        // kind → 池过滤模板 + 费用参数槽（"exact" 精确费用 / "max" 费用上限 / null 无参数）。
        // costParam kind 的模板费用格空着，Declare 给了 cost 才实例化出这张卡的 filter。
        private static readonly Dictionary<string, (OfflinePoolFilter Template, string CostParam)> Recipes = Load();

        // 键是卡的 AssetId，登记表加载时写一次，对局之间不变。写法同 FamilyRules.Declare（重复声明覆盖）。
        private static readonly Dictionary<int, OfflinePoolFilter> Declared =
            new Dictionary<int, OfflinePoolFilter>();

        /// <summary>卡在自己的 Configure 里声明发现配方；costParam kind 必须给 cost，固定 kind 不收 cost。</summary>
        public static void Declare(Card card, string kind, int cost = 0)
        {
            if (card == null) throw new InvalidOperationException("discover-recipes: Declare needs a card.");
            if (!Recipes.TryGetValue(kind, out var recipe))
                throw new InvalidOperationException($"discover-recipes: unknown kind {kind}.");
            if (recipe.CostParam == null)
            {
                if (cost != 0)
                    throw new InvalidOperationException($"discover-recipes: kind {kind} takes no cost, got {cost}.");
                Declared[card.AssetId] = recipe.Template;
                return;
            }
            if (cost < 1)
                throw new InvalidOperationException($"discover-recipes: kind {kind} needs a cost of at least 1.");
            (int? min, int? max) = recipe.CostParam == "exact" ? ((int?)cost, (int?)cost) : (null, (int?)cost);
            Declared[card.AssetId] = new OfflinePoolFilter(PoolScope.Standard,
                recipe.Template.ClassMode, null, recipe.Template.Type, min, max, recipe.Template.Race,
                recipe.Template.MultipleMinionTypes, recipe.Template.SpellSchool, recipe.Template.Rarity,
                recipe.Template.Keyword, null, null, null, null, null, true);
        }

        /// <summary>这张卡的发现池过滤；没声明的卡（含 null）返回 null，不抛。</summary>
        public static OfflinePoolFilter? RecipeOf(Card card) =>
            card != null && Declared.TryGetValue(card.AssetId, out var filter) ? filter : null;

        /// <summary>已知 kind 清单：目录一致性闸的读点（CatalogsProof 与 discover-recipes 证明用它）。</summary>
        public static IReadOnlyList<string> Kinds => KnownKinds;

        private static Dictionary<string, (OfflinePoolFilter, string)> Load()
        {
            var known = new HashSet<string>(KnownKinds, StringComparer.Ordinal);
            var recipes = new Dictionary<string, (OfflinePoolFilter, string)>(StringComparer.Ordinal);
            foreach (var row in Catalogs.Require("discover-recipes").EnumerateObject())
            {
                if (recipes.ContainsKey(row.Name))
                    throw new InvalidOperationException($"discover-recipes: duplicate kind {row.Name}.");
                if (!known.Remove(row.Name))
                    throw new InvalidOperationException(
                        $"discover-recipes: kind {row.Name} is not in DiscoverRecipeRules.KnownKinds.");
                var spec = row.Value;
                if (spec.ValueKind != JsonValueKind.Object)
                    throw new InvalidOperationException($"discover-recipes: kind {row.Name} spec is not an object.");
                recipes[row.Name] = (Build(row.Name, spec), Cell(row.Name, spec, "costParam"));
            }
            if (known.Count > 0)
                throw new InvalidOperationException(
                    $"discover-recipes: known kinds missing from the catalog: {string.Join(", ", known)}.");
            return recipes;
        }

        // 一行 spec → 一个发现池过滤（费用格只由 Declare 的 cost 填）。
        private static OfflinePoolFilter Build(string kind, JsonElement spec)
        {
            var classMode = Cell(kind, spec, "classMode") is string cm
                ? ParseEnum<PoolClassMode>(kind, "classMode", cm) : PoolClassMode.ControllerAndNeutral;
            CardType? type = Cell(kind, spec, "type") is string t ? ParseEnum<CardType>(kind, "type", t) : null;
            Race? race = Cell(kind, spec, "race") is string r ? ParseEnum<Race>(kind, "race", r) : null;
            GameTag? keyword = Cell(kind, spec, "keyword") is string k ? ParseEnum<GameTag>(kind, "keyword", k) : null;
            return new OfflinePoolFilter(PoolScope.Standard, classMode, null, type, null, null, race,
                false, null, null, keyword, null, null, null, null, null, true);
        }

        // 读一个字符串格子；格子缺着给 null，格子的值不是字符串算转录错误。
        private static string Cell(string kind, JsonElement spec, string name)
        {
            if (!spec.TryGetProperty(name, out var cell)) return null;
            if (cell.ValueKind != JsonValueKind.String)
                throw new InvalidOperationException($"discover-recipes: kind {kind} cell {name} is not a string.");
            var value = cell.GetString();
            if (name == "costParam" && value != "exact" && value != "max")
                throw new InvalidOperationException($"discover-recipes: kind {kind} costParam must be exact or max, got {value}.");
            return value;
        }

        private static T ParseEnum<T>(string kind, string name, string value) where T : struct, Enum
        {
            if (!Enum.TryParse<T>(value, out var parsed) || !Enum.IsDefined(parsed))
                throw new InvalidOperationException(
                    $"discover-recipes: kind {kind} cell {name} is not a {typeof(T).Name} value: {value}.");
            return parsed;
        }
    }
}
