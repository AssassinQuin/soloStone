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
    internal static partial class Shattershambler
    {

        // TID_078e：「你的下一个亡语随从的法力值消耗减少（1）点，但会在使用后立即死亡。」
        // 减费照 RagingFelscreamer 的邪能之吼（BT_416e）写：挂在控制器上的附魔带一个手牌光环，手里带亡语的随从都减（1）。
        // “立即死亡”：附魔上还有一个触发器，本家打出的亡语随从结算完（战吼之后）就被摧毁（亡语照常触发），
        // 然后撤掉附魔，其余的牌恢复原价。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 300140b95cfc）。
        [LeagueCard("TID_078e", 89054, Version = "a2f3a7049877")]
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
    }
}
