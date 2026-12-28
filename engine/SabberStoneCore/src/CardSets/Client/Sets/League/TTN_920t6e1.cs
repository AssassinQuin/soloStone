// 已隐形（TTN_920t6e1）单卡行为文件：潜行附魔，本方回合开始时撤掉（「直到你的下个回合」）。
// 挂钩点：LeagueCardAttribute 自动登记（facts 行 105053）；隐形力场（TTN_920t6）施放时挂它。
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>已隐形（TTN_920t6e1）：潜行，本方回合开始时撤掉（潜行被攻击打破走引擎既有口径
    /// HasStealth=false；附魔撤除时效果配对还原）。</summary>
    internal static class Cloaked
    {
        [LeagueCard("TTN_920t6e1", 105053, Version = "93cc75214df2")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Enchant = new Enchant(Effects.StealthEff),
                Trigger = new Trigger(TriggerType.TURN_START) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    RemoveAfterTriggered = true,
                    SingleTask = RemoveEnchantmentTask.Task
                }
            };
        }
    }
}
