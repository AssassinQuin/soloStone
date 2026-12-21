using System;
using System.Collections.Generic;
using System.Text.Json;

namespace SabberStoneCore.Loader
{
    /// <summary>
    /// facts/league/catalogs/ 的常备目录（策划表）：规则层和加载器不再点名卡牌清单，按目录名取。
    /// 文件随程序集嵌入（SabberStoneCore.csproj 的 catalogs 通配，LogicalName
    /// SabberStoneCore.Resources.Facts.League.Catalogs.&lt;名字&gt;.json），维护只动 facts 文件，引擎代码零改动。
    /// 每个目录是一个 JSON 对象；值可以是字符串数组（卡牌清单/伴生包）或嵌套对象，取用方按自己的形状解析。
    /// 目录必须能通过 catalogs proof（每个 id 都在卡表里）。
    /// </summary>
    public static class Catalogs
    {
        private static readonly Dictionary<string, JsonElement> ByName = Load();

        private static Dictionary<string, JsonElement> Load()
        {
            var loaded = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
            var assembly = typeof(Catalogs).Assembly;
            const string prefix = "SabberStoneCore.Resources.Facts.League.Catalogs.";
            foreach (string resource in assembly.GetManifestResourceNames())
            {
                if (!resource.StartsWith(prefix, StringComparison.Ordinal)) continue;
                using (var stream = assembly.GetManifestResourceStream(resource))
                using (var document = JsonDocument.Parse(stream))
                    loaded[resource[prefix.Length..].Replace(".json", "", StringComparison.Ordinal)] =
                        document.RootElement.Clone();
            }
            return loaded;
        }

        /// <summary>按名字取目录；没有这个目录返回 false（调用方决定是缺省还是报错）。</summary>
        public static bool TryGet(string name, out JsonElement element) => ByName.TryGetValue(name, out element);

        /// <summary>按名字取目录，缺了就抛（标准报错）。键要转译（枚举/数字解析）的取用方走这里，只省样板。</summary>
        public static JsonElement Require(string name) =>
            ByName.TryGetValue(name, out var element) ? element
                : throw new InvalidOperationException($"catalogs: {name} is missing from facts/league/catalogs/.");

        /// <summary>对象目录读成 string→string 映射（ordinal）。取用方：键值都原样用的串映射。</summary>
        public static IReadOnlyDictionary<string, string> StringMap(string name)
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var row in Require(name).EnumerateObject())
                map[row.Name] = row.Value.GetString()
                    ?? throw new InvalidOperationException($"catalogs: {name}/{row.Name} value is not a string.");
            return map;
        }

        /// <summary>对象目录读成 string→串列表映射（ordinal）。取用方：荣耀包伴生、分身三连体一类。</summary>
        public static IReadOnlyDictionary<string, IReadOnlyList<string>> StringListMap(string name)
        {
            var map = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
            foreach (var row in Require(name).EnumerateObject())
            {
                var values = new List<string>();
                foreach (var cell in row.Value.EnumerateArray()) values.Add(cell.GetString());
                map[row.Name] = values.AsReadOnly();
            }
            return map;
        }

        /// <summary>对象目录的键集（键本身是卡 id，值是元数据）。取用方：不可预测变形、实体引用卡一类。</summary>
        public static IReadOnlySet<string> IdSet(string name)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var row in Require(name).EnumerateObject())
                if (!ids.Add(row.Name))
                    throw new InvalidOperationException($"catalogs: duplicate key {name}/{row.Name}.");
            return ids;
        }

        /// <summary>根数组目录读成 id 串列表。取用方：随机目标名单一类成员判断。</summary>
        public static IReadOnlyList<string> IdArray(string name)
        {
            var ids = new List<string>();
            foreach (var cell in Require(name).EnumerateArray()) ids.Add(cell.GetString());
            return ids.AsReadOnly();
        }
    }
}
