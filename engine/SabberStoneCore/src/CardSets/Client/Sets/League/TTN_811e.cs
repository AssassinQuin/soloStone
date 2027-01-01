using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class OdynPrimeDesignate
    {

        // 衍生附魔：英雄获得护甲时，当回合获得等量攻击力；双方的回合结束各清一次
        // （MultiTrigger 的写法同炉底燃料）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 6218b7594912）。
        [LeagueCard("TTN_811e", 100872, Version = "65825079f580")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Trigger = new MultiTrigger(
                    new Trigger(TriggerType.ARMOR) {
                        TriggerSource = TriggerSource.FRIENDLY,
                        FastExecution = true,
                        SingleTask = Gain
                    },
                    new Trigger(TriggerType.TURN_END) {
                        EitherTurn = true,
                        FastExecution = true,
                        SingleTask = Reset
                    })
            };
        }
    }
}
