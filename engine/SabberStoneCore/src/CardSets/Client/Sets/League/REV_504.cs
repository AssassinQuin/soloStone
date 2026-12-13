using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 脱罪力证（REV_504，dbf 77642）：3 费法师冰霜法术（卡表 CLASS=4 RARITY=4 CARDTYPE=5 COST=3 SPELL_SCHOOL=3），
    /// 卡表文本「直到你的下个回合，你的英雄每次只会受到1点伤害。」（facts/league/source/cards.zh.json；Hearthstone
    /// Wiki 的 Solid Alibi 页，2026-12-13 下载原页读过，页面没有 Notes；补丁记录的最后一条是「Patch 27.0.3.182995
    /// (2023-08-08): Now costs 3 (Up from 2)」，现行 3 费）。
    /// <para>施放就是给英雄挂附魔 REV_504e（AddEnchantmentTask 到 EntityType.HERO，写法同野火 BAR_546）；「每次只会
    /// 受到1点伤害」是 Actions/DamageCapRules 的声明机制，规则出处和读法都在那个文件的注释里。</para>
    /// </summary>
    internal static class SolidAlibi
    {
        internal const int DbfId = 77642;
        internal const int EnchantmentDbfId = 79146;   // REV_504e

        [LeagueCard("REV_504", 77642, Version = "d6c060875725")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new AddEnchantmentTask("REV_504e", EntityType.HERO) };
        }

        /// <summary>
        /// 附魔脱罪力证（REV_504e，dbf 79146）：卡表文本「直到你的下个回合开始，你的英雄每次只会受到1点伤害。」
        /// （facts/league/source/cards.zh.json）。上限由 <see cref="DamageCapRules.Declare"/> 声明（N=1）；期限是
        /// 「直到你的下个回合开始」——附魔带一个自己的回合开始触发自摘（写法同处理证据的 REV_507e：TURN_START
        /// 不带 EitherTurn 时只在拥有者的回合开始发，RemoveAfterTriggered + RemoveEnchantmentTask），所以对手的整个
        /// 回合都受保护，自己的下个回合一开始附魔就撤了。
        /// </summary>
        [LeagueCard("REV_504e", 79146, Version = "6656a09b26ee")]
        internal static void ConfigureEnchantment(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            DamageCapRules.Declare(card, 1);
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.TURN_START) {
                    RemoveAfterTriggered = true, SingleTask = RemoveEnchantmentTask.Task }
            };
        }
    }
}
