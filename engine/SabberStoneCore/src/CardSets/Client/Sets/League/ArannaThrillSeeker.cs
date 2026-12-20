using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using System.Linq;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 极限追逐者阿兰娜（VAC_501，dbf 105540）：5 费 5/5（牧师游客只是牌表构建规则，不进行为）。
    /// 「你的英雄在你的回合中受到的伤害会转移给一个随机敌人。」
    /// PREDAMAGE 触发挂在阿兰娜身上，TriggerSource.HERO 限定受击者是己方英雄；
    /// Condition 限定「你的回合」且伤害额大于 0；结算时把 PREDAMAGE 的事件额清零
    /// （Character.TakeDamage 会照额取消这一击，写法同 TIME_TRAVEL 的 FluxRevenant），
    /// 再按原伤害来源把同额伤害转嫁给随机一个敌方角色（敌方随从 + 敌方英雄，等概率）。
    /// 转嫁走的是对方的 TakeDamage，圣盾、护甲、免疫照常结算；对面也有阿兰娜时会接着转回来，符合文本。
    /// </summary>
    internal static class ArannaThrillSeeker
    {
        internal const int DbfId = 105540;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 b39c3be624b0）。
        [LeagueCard("VAC_501", 105540, Version = "b39c3be624b0")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.PREDAMAGE) {
                TriggerSource = TriggerSource.HERO,
                FastExecution = true,
                Condition = new SelfCondition(me => {
                    var data = me.Game.CurrentEventData;
                    return data != null && data.EventNumber > 0
                        && me.Game.CurrentPlayer == me.Controller;
                }),
                SingleTask = new CustomTask((g, c, s, t, k) => {
                    var data = g.CurrentEventData;
                    int amount = data?.EventNumber ?? 0;
                    if (amount <= 0) return;
                    data.EventNumber = 0;                     // 取消打在英雄身上的这一击
                    var enemies = c.Opponent.BoardZone.Interactable.Cast<ICharacter>()
                        .Append(c.Opponent.Hero).ToArray();
                    ICharacter victim = enemies[g.Random.Next(enemies.Length)];
                    new EffectContext(g, c.Id, data.EventSource.Id, victim.Id, k)
                        .Damage(victim.Id, amount);
                })
            } };
        }
    }
}
