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
    }
}
