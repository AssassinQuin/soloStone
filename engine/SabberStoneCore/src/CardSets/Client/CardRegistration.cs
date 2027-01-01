// 特性登记共用一次反射扫描，按原有两个装载阶段分别执行。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using SabberStoneCore.Model;
using SabberStoneCore.src.Loader;

namespace SabberStoneCore.CardSets.Client
{
    internal static class CardRegistration
    {
        private static readonly (LeagueCardAttribute Spec, Action<Card> Configure)[] Entries = Discover();

        private static (LeagueCardAttribute, Action<Card>)[] Discover()
        {
            var rows = typeof(LeagueCardAttribute).Assembly.GetTypes()
                .SelectMany(type => type.GetMethods(BindingFlags.Static | BindingFlags.Instance
                    | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                .SelectMany(method => method.GetCustomAttributes<LeagueCardAttribute>()
                    .Select(spec => (Spec: spec, Method: method)))
                .OrderBy(entry => entry.Spec.Id, StringComparer.Ordinal);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var assets = new HashSet<int>();
            var entries = new List<(LeagueCardAttribute, Action<Card>)>();
            foreach (var (spec, method) in rows)
            {
                if (string.IsNullOrWhiteSpace(spec.Id) || spec.DbfId <= 0
                    || !method.IsStatic || method.ContainsGenericParameters || method.ReturnType != typeof(void)
                    || method.GetParameters().Length != 1 || method.GetParameters()[0].ParameterType != typeof(Card))
                    throw new InvalidOperationException("Invalid card module: " + method);
                if (!ids.Add(spec.Id) || !assets.Add(spec.DbfId))
                    throw new InvalidOperationException($"Duplicate card module: {spec.Id} ({spec.DbfId})");
                ValidateLegacy(spec, CardDefs.Instance.Get.ContainsKey(spec.Id));
                if (string.IsNullOrWhiteSpace(spec.Version) && Loader.LeagueFacts.HasCardTableRow(spec.Id))
                    throw new InvalidOperationException("Card module must pin Version: " + spec.Id);
                entries.Add((spec, (Action<Card>)method.CreateDelegate(typeof(Action<Card>))));
            }
            return entries.ToArray();
        }

        /// <summary>防止新增或移除上游定义时静默改变单卡的初始行为。</summary>
        internal static void ValidateLegacy(LeagueCardAttribute spec, bool hasLegacy)
        {
            if (spec.UsesLegacy != hasLegacy)
                throw new InvalidOperationException($"CardDef mismatch for {spec.Id}: UsesLegacy={spec.UsesLegacy}, found={hasLegacy}");
        }

        /// <summary>按装载阶段登记行为，同阶段内按卡牌 ID 排序。</summary>
        internal static void Apply(bool standardModule, Action<int, string, Action<Card>> register)
        {
            foreach (var (spec, configure) in Entries)
            {
                if (spec.StandardModule != standardModule) continue;
                if (EffectModules.HasModule(spec.DbfId))
                    throw new InvalidOperationException("Card behaviour is registered twice: " + spec.Id);
                register(spec.DbfId, spec.Id, configure);
                // 旧的 LeagueVersions 仅表示晚期登记，训练和卡池普查依赖这个边界。
                if (!standardModule) EffectModules.LeagueVersions.Add((spec.Id, spec.Version));
            }
        }
    }
}
