using System.Linq;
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
    /// 巨怪塔迪乌斯（NX2_033）：「嘲讽。你的法力值消耗为奇数的牌的法力值消耗减少（2）点。
    /// （每回合切换极性！）」嘲讽来自定义里的 TAUNT 标签。极性是塔迪乌斯自己的状态：打出时
    /// 从奇数极性开始（无论全局第几回合），在自己的每个回合开始翻转一次（私有标签 31501 记在
    /// 本体上，没挂标签就是奇数极性）。手牌光环是 Restless 的：回合开始触发先翻极性，随后
    /// 引擎的回合开始光环更新按新极性重算一遍谁在优惠名单里。「奇数」按牌的印制费用算。
    /// 近似：场上有多只塔迪乌斯时共享第一只的极性（各自独立极性的口径文本没说）。
    /// </summary>
    internal static class ThaddiusMonstrosity
    {
        internal const int DbfId = 86722;

        // 私有标签（引擎私有段 31xxx 的空位）：1 = 奇数极性，0 = 偶数极性；没挂标签按奇数算。
        private static readonly GameTag PolarityTag = (GameTag)31501;

        private static readonly SelfCondition PolarityMatches = new SelfCondition(p =>
        {
            var thaddius = p.Controller.BoardZone.Interactable.FirstOrDefault(m => m.Card.Id == "NX2_033");
            bool odd = thaddius == null || thaddius[PolarityTag] == 0;
            return (p.Card.Cost % 2 == 1) == odd;
        });

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 b24a88c478bd）。
        [LeagueCard("NX2_033", 86722, Version = "b24a88c478bd")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2)) {
                    Restless = true,
                    Condition = PolarityMatches
                },
                Trigger = new Trigger(TriggerType.TURN_START) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask(FlipPolarity)
                }
            };
        }

        // 自己的回合开始：极性翻转一次。
        private static void FlipPolarity(Game game, Controller controller, IEntity source,
            IPlayable target, TaskStack stack)
        {
            if (source is Minion thaddius)
                thaddius[PolarityTag] = thaddius[PolarityTag] == 0 ? 1 : 0;
        }
    }
}
