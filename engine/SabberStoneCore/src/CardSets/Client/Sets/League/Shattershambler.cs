using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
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
    /// 碎冰蹒跚者（TID_078）：「战吼：你的下一个亡语随从的法力值消耗减少（1）点，但会在使用后立即死亡。」
    /// 战吼给施法者挂上附魔 TID_078e，减费和“使用后立即死亡”都在附魔上；打出下一个亡语随从之前一直在（文本没有“本回合”）。
    /// </summary>
    internal static class Shattershambler
    {
        internal const int DbfId = 76259;
        internal const int ShamblesDbfId = 89054;     // TID_078e
        private const string ShamblesId = "TID_078e";

        // 亡语随从：卡表上带亡语的随从，或者后来被加了亡语的。
        private static readonly SelfCondition IsDeathrattleMinion = new SelfCondition(p => p is Minion minion && minion.HasDeathrattle);

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 4bf57f3ff4a1）。
        [LeagueCard("TID_078", 76259, Version = "4bf57f3ff4a1")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) =>
                Generic.AddEnchantmentBlock(game, Cards.FromId(ShamblesId), (IPlayable)source, controller)) };
        }

        // TID_078e：「你的下一个亡语随从的法力值消耗减少（1）点，但会在使用后立即死亡。」
        // 减费照 RagingFelscreamer 的邪能之吼（BT_416e）写：挂在控制器上的附魔带一个手牌光环，手里带亡语的随从都减（1）。
        // “立即死亡”：附魔上还有一个触发器，本家打出的亡语随从结算完（战吼之后）就被摧毁（亡语照常触发），
        // 然后撤掉附魔，其余的牌恢复原价。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 300140b95cfc）。
        [LeagueCard("TID_078e", 89054, Version = "300140b95cfc")]
        internal static void ConfigureShambles(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1)) { Condition = IsDeathrattleMinion },
                Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = IsDeathrattleMinion,
                    SingleTask = new CustomTask(KillThenExpire)
                }
            };
        }

        private static void KillThenExpire(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            // 打出的随从结算完已经不在战场上的（比如被自己的战吼送回了手牌）没有可摧毁的东西，附魔照样用掉。
            if (target is Minion minion && minion.Zone == minion.Controller.BoardZone) minion.Destroy();
            RemoveEnchantmentTask.Task.Process(game, controller, source, null, stack);
        }
    }
}
