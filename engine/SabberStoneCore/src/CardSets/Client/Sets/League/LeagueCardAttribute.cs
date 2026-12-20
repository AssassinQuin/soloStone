using System;
using System.Linq;
using System.Reflection;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 单卡文件自己登记行为：把 <c>[LeagueCard("ID", dbfId, Version = "指纹")]</c> 挂在 <c>static void Configure(Card)</c> 上
    /// （校正卡再加 <c>Corrected = true</c>），
    /// 一张卡一个文件，反射自动扫描全部程序集，不用再往任何登记表里加一行。编译器生成的文件在 Sets/League/Compiled。
    /// 基础定义卡（无卡表行、无指纹）写 <c>[LeagueCard("ID", dbfId)]</c>，不带 Version。
    /// 指纹是这张卡在卡表里的版本（tools/league/carddb.py 的 card_version：数值和文本）。补丁改了卡，指纹就对不上：
    /// 编译器生成的文件由它重新生成（tools/league/cardgen），手写的由 league-versions 这个 proof 一次列全。
    /// </summary>
    [AttributeUsage(AttributeTargets.Method)]
    internal sealed class LeagueCardAttribute : Attribute
    {
        internal string Id { get; }
        internal int DbfId { get; }
        // 这两个在特性里写成 Version = "…"、Corrected = true。特性的具名参数必须是可读写的 public 属性：只读的不行，internal 的也不行
        // （CS0617），所以特性类是 internal 的，这两个属性是 public 的。
        public string Version { get; set; }
        // 行为配在联赛对局用的校正版上：卡在自带的文件里已有，数值或文本被卡表改过（EffectModules.ApplyLeague 的 RegisterId）。
        public bool Corrected { get; set; }

        internal LeagueCardAttribute(string id, int dbfId)
        {
            Id = id; DbfId = dbfId;
        }

        internal static void Apply(Action<int, string, Action<Card>> register, Action<string, Action<Card>> registerId)
        {
            var entries = typeof(LeagueCardAttribute).Assembly.GetTypes()
                .SelectMany(type => type.GetMethods(BindingFlags.Static | BindingFlags.Instance
                    | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                .SelectMany(method => method.GetCustomAttributes<LeagueCardAttribute>()
                    .Select(spec => new { Method = method, Spec = spec }))
                .OrderBy(entry => entry.Spec.Id, StringComparer.Ordinal).ToArray();
            foreach (var entry in entries)
            {
                var method = entry.Method;
                var spec = entry.Spec;
                bool baseRow = !spec.Corrected && string.IsNullOrWhiteSpace(spec.Version);
                if (string.IsNullOrWhiteSpace(spec.Id) || spec.DbfId <= 0 || (spec.Corrected && string.IsNullOrWhiteSpace(spec.Version))
                    || !method.IsStatic || method.ContainsGenericParameters || method.ReturnType != typeof(void)
                    || method.GetParameters().Length != 1 || method.GetParameters()[0].ParameterType != typeof(Card))
                    throw new InvalidOperationException("Invalid league card module: " + method);
                var configure = (Action<Card>)method.CreateDelegate(typeof(Action<Card>));
                // 一张卡只登记一次。第二份数值会让整张卡表加载不了，所以在这里说清楚是哪张卡。
                if (EffectModules.LeagueVersions.Any(added => added.Id == spec.Id) || EffectModules.HasLeagueId(spec.Id))
                    throw new InvalidOperationException("League card behaviour is registered twice: " + spec.Id);
                if (spec.Corrected)
                {
                    registerId(spec.Id, configure);
                }
                else
                {
                    if (EffectModules.HasModule(spec.DbfId))
                        throw new InvalidOperationException("League card behaviour is registered twice: " + spec.Id);
                    // 联赛对局用的是校正版，配在注册表那张上的行为联赛里永远走不到。
                    if (Loader.LeagueFacts.TryGetCorrected(spec.Id, out _))
                        throw new InvalidOperationException("League card module must set Corrected = true, the card has a corrected definition: "
                            + spec.Id);
                    // 基础定义卡（自带文件里、数值和卡表一致）没有卡表行、没有指纹可钉：不带 Version；有卡表行的必须钉 Version。
                    if (baseRow && Loader.LeagueFacts.HasCardTableRow(spec.Id))
                        throw new InvalidOperationException("League card module has a card-table row and must pin Version: " + spec.Id);
                    register(spec.DbfId, spec.Id, configure);
                }
                EffectModules.LeagueVersions.Add((spec.Id, spec.Version));
            }
        }
    }
}
