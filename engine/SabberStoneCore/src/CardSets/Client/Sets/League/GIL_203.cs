using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 责难（GIL_203，2 费圣骑士法术）：「下个回合敌方法术的法力值消耗增加（5）点。」
    /// 附魔 GIL_203e（Rebuked）挂在施法者的对手身上，光环加的是对手的手牌。上游的生效窗口错了：
    /// 光环当场就生效、在施法者回合结束就撤（GIL_203e 的 RemoveTrigger 是「施法者对手的回合结束」，
    /// 即施法者的回合结束）。实战日志（2026-12-14，本机记录库 game-2026_12_14_19_14_53-03/-04/-05，
    /// 追踪表问题清单之外）给的窗口是：施法的当回合不生效（对方手牌原价），下个回合（被施法者的回合）
    /// 生效，那个回合结束回到原价——卡面「下个回合」就是这个意思，引擎当时是提前了一个阶段。
    /// 改法照实战：光环的条件加上「这张牌的主人是当前玩家」，移除条件用同一个（主人回合结束撤）。
    /// 出处：GIL_203 卡页（Hearthstone Wiki，2026-12-14 下载原页读过）和上面那份日志。
    /// GIL_203 在卡表里没有行（基文件的行与卡表一致），走基行文件登记，不带 Version。
    /// </summary>
    internal static class Rebuke
    {
        internal const int EnchantDbfId = 49205;

        // 附魔的主人是当前玩家：光环只在被施法者的回合生效，移除条件也在那个回合结束才满足（IsCurrentPlayer）。
        private static readonly SelfCondition OwnersTurn = SelfCondition.IsCurrentPlayer;

        [LeagueCard("GIL_203", 46621, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new AddEnchantmentTask("GIL_203e", EntityType.OP_CONTROLLER) };
        }

        [LeagueCard("GIL_203e", 49205, UsesLegacy = true)]
        internal static void ConfigureEnchantment(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Aura = new Aura(AuraType.OP_HAND, Effects.AddCost(5)) {
                    Condition = new SelfCondition(p => p is Spell && OwnersTurn.Eval(p)),
                    RemoveTrigger = (TriggerType.TURN_END, SelfCondition.IsOpTurn),
                    // 回合一换条件就要重估（Aura.Update 里的 RenewAll）：RenewAll 原本不认 OP_HAND，Aura.cs 补了这一分支。
                    Restless = true
                }
            };
        }
    }
}
