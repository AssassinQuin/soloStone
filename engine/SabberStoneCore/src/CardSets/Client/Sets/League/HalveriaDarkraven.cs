using System.Linq;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 哈维利亚·墨鸦（ETC_399，dbf 96999）：4 费 3/3 突袭（突袭随卡表）。
    /// 「在一个友方突袭随从攻击后，使你的随从获得+1攻击力。」
    /// AFTER_ATTACK 触发（TriggerSource.FRIENDLY 限定攻击者是己方，写法同洛卡拉），
    /// Condition 检查攻击者是突袭随从（哈维利亚自己攻击也算）；结算时给当场每个友方随从
    /// 挂衍生附魔 ETC_399e（+1 攻击，永久）。
    /// </summary>
    internal static class HalveriaDarkraven
    {
        internal const int DbfId = 96999;
        internal const int EnchantDbfId = 97001;
        internal const string EnchantId = "ETC_399e";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 24250001b21b）。
        [LeagueCard("ETC_399", 96999, Version = "24250001b21b")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK) {
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = new SelfCondition(m => m is Model.Entities.Minion minion && minion.IsRush),
                SingleTask = new CustomTask((g, c, s, t, k) => {
                    var ctx = new EffectContext(g, c.Id, s.Id, t?.Id, k);
                    foreach (Minion minion in c.BoardZone.Interactable)
                        ctx.GiveBuff(minion.Id, EnchantId);
                })
            } };
        }

        // 衍生附魔：+1 攻击。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 9fa525f27a1a）。
        [LeagueCard("ETC_399e", 97001, Version = "9fa525f27a1a")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1)) };
        }
    }
}
