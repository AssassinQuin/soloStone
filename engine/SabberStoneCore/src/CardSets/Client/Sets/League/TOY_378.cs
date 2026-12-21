using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 星空投影球（TOY_378，dbf 103354）：10 费法术。「再次施放你在本局对战中施放过的法术，
    /// 每种法力值消耗各随机一个。（尽可能以敌人为目标）」从对局历史事实的施放记录里取本玩家
    /// 亲手施放、结算完成的法术，按原费用分组，每组随机取一个定义，逐一作为效果施放；
    /// 目标候选给敌方角色（候选全不合法时改在全部合法目标里挑，一个都没有法术就落空）。费用按施放当时的定义费用算。
    /// </summary>
    internal static class GalacticProjectionOrb
    {
        internal const int DbfId = 103354;

        /// <summary>重放保护（私有标签，记在控制器上）：重放出去的投影球不再继续重放。
        /// 真实对局里这种自指循环由服务器在循环过深时终止；引擎里按层数截断。</summary>
        private const GameTag Resolving = (GameTag)32562;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 688c066eafb8）。
        [LeagueCard("TOY_378", 103354, Version = "688c066eafb8")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludedFromGeneration = true; // 生成排除（wiki Generate 页）：重放施放记录的自指循环卡不生成。
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) =>
            {
                if (c[Resolving] > 0) return;
                c[Resolving] = 1;
                try
                {
                    foreach (var definition in LeagueMageCasts.PlayerCasts(c)
                        .GroupBy(f => f.Definition.ReadDefinition().Cost)
                        .Select(group => group.ElementAt(g.Random.Next(group.Count())).Definition.ReadDefinition()))
                        LeagueMageCasts.Cast(g, c, s, definition, LeagueMageCasts.EnemyCandidates(c));
                }
                finally { c[Resolving] = 0; }
            }) };
        }
    }
}
