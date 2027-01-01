using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class SolidAlibi
    {

        /// <summary>
        /// 附魔脱罪力证（REV_504e，dbf 79146）：卡表文本「直到你的下个回合开始，你的英雄每次只会受到1点伤害。」
        /// （facts/league/source/cards.zh.json）。上限由 <see cref="DamageCapRules.Declare"/> 声明（N=1）；期限是
        /// 「直到你的下个回合开始」——附魔带一个自己的回合开始触发自摘（写法同处理证据的 REV_507e：TURN_START
        /// 不带 EitherTurn 时只在拥有者的回合开始发，RemoveAfterTriggered + RemoveEnchantmentTask），所以对手的整个
        /// 回合都受保护，自己的下个回合一开始附魔就撤了。
        /// </summary>
        [LeagueCard("REV_504e", 79146, Version = "7a1d6d6fc25f")]
        internal static void ConfigureEnchantment(Card card)
        {
            card.Implemented = true;
            DamageCapRules.Declare(card, 1);
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.TURN_START) {
                    RemoveAfterTriggered = true, SingleTask = RemoveEnchantmentTask.Task }
            };
        }
    }
}
