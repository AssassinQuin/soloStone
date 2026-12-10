using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.DRG
{
    /// <summary>
    /// 倒霉信天翁（DRG_071，中立 3 费 4/3 野兽）：「亡语：将两只 1/1 信天翁洗入对手的牌库。」
    /// 照 Iron Juggernaut（GVG_056）的写法：AddCardTo 到 OP_DECK，amount 2，引擎把连续两次插排成一个生成事件，
    /// 洗进的是随机位置（Generic.ShuffleIntoDeck）。衍生物 DRG_071t（1/1 信天翁）是白板，无行为。
    /// </summary>
    internal static class BadLuckAlbatross
    {
        internal const int DbfId = 55421;
        internal const int TokenDbfId = 55437;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                DeathrattleTask = new AddCardTo("DRG_071t", EntityType.OP_DECK, 2)
            };
        }

        // 衍生物：1/1 白板信天翁，只登记已实现 + 不进随机池。
        internal static void ConfigureToken(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }
    }
}
