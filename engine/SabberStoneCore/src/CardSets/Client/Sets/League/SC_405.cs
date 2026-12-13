using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 超级电容器（SC_405，dbf 112866）：2 费 1/1 圣骑士稀有机械，星舰配件（定义行 3568，StarshipRules.IsPiece）。
    /// 「星舰配件。战吼：每有一个其他友方随从，便获得+1/+1。发射时也会触发。」
    /// 战吼和「发射时也会触发」是同一个任务：Configure 里把它同时挂 Power.PowerTask 和
    /// card.StarshipLaunchTask（发射时以船为来源再算一次「其他友方随从」，船自己不算）。
    /// 「其他友方随从」用战场共用的计数（BoardZone.CountInteractable，来源除外），逐点挂附魔 SC_405e。
    /// </summary>
    internal static class UltraCapacitor
    {
        internal const string Enchant = "SC_405e";

        // 每有一个其他友方随从 +1/+1：一张一张挂 SC_405e（BusyBot 的 +1/+1、Sargeras 邪能灌注的挂法）。
        private static readonly ISimpleTask Gain = new CustomTask((g, c, s, t, k) => {
            var body = (IPlayable)s;
            int count = c.BoardZone.CountInteractable(m => m.Id != body.Id);
            for (int i = 0; i < count; i++)
                Generic.AddEnchantmentBlock(g, Cards.FromId(Enchant), body, body);
        });

        [LeagueCard("SC_405", 112866, Version = "d472027e067c")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = Gain };
            card.StarshipLaunchTask = Gain;
        }

        // 自我复制（SC_405e，dbf 113854）：「+1/+1。」
        [LeagueCard("SC_405e", 113854, Version = "94fc9ef0890d")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(1)) };
        }
    }
}
