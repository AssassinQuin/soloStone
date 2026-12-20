using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 太空海盗（GDB_333，dbf 112049）：1 费 2/1 海盗（中性，深暗之地）。
    /// 「<b>亡语：</b>你的下一张武器牌法力值消耗减少（1）点。」
    /// 亡语给自己一方挂血帆桨手的同一张附魔 CS3_008e（Generic.AddEnchantmentBlock，写法同
    /// 血帆桨手 BloodsailDeckhand）：那张附魔的手牌光环只对武器生效（-1 费），打出武器的那一刻
    /// 整个移除——「下一张武器只吃这一次便宜」，跨回合一直在。卡面文本与 CS3_008e 的行一字不差。
    /// 规则来源：hearthstone.wiki.gg 的 Space Pirate 词条（2026-12-20 读取）：没有 Rulings/Notes 节。
    /// </summary>
    internal static class SpacePirate
    {
        // 血帆桨手（CS3_008）的「下一张武器 -1 费」附魔，行为写在 BloodsailDeckhand.ConfigureEnchant。
        internal const string EnchantId = "CS3_008e";

        [LeagueCard("GDB_333", 112049, Version = "562993357cb7")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                Generic.AddEnchantmentBlock(g, Cards.FromId(EnchantId), (IPlayable)s, c)) };
        }
    }
}
