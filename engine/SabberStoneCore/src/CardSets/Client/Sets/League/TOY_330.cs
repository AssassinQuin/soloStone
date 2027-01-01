using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 奇利亚斯豪华版3000型（TOY_330，dbf 102983）：可收集的卡本身是 0 费 0/0 机械，构筑时选两个模块。
    /// 规则（Hearthstone Wiki 的 Zilliax Deluxe 3000，2026-12-12 查）：必须正好选两个模块；两个模块的攻击力、生命值、费用和
    /// 全部卡面文字合成一张牌；外观件（TOY_330t5…t12）纯粹是外观，不影响对局；不进随机和发现池；不能放进乐队经理的乐队。
    /// 合成在开局建牌库时做（Actions/DeckbuildingRules 的 StartingCard → GeneratedDefinitionRules.Deluxe，和僵尸野兽是同一个合成器）：
    /// 牌库里的这张牌一开始就是合成后的样子——费用、属性值是两个模块的和，关键词取并集，战吼、亡语、触发、光环按模块拼起来，
    /// 模块编号记在标签 471、472 上。所以模块自己各写各的行为，合成去读它们；这里的 Configure 只把可收集的卡标成有行为。
    /// </summary>
    internal static partial class ZilliaxDeluxe3000
    {
        internal const string DoubledAttack = "TOY_330t94e";

        [LeagueCard("TOY_330", 102983, Version = "ed5b6af8e125")]
        internal static void Configure(Card card)
        {
            // 对局里它只会以合成后的样子出现（没有模块的牌表，引擎不开局）；不进老随机池。
            card.Implemented = true;
        }
    }
}
