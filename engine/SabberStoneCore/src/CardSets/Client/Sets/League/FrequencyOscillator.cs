using System.Linq;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 频率振荡机（ETC_106，dbf 92249）：1 费 1/3 机械。
    /// 「战吼：你的下一张机械牌的法力值消耗减少（1）点。」
    /// 手牌费用光环：手牌里的机械全部 -1 费。打出随从的触发把光环整个撤掉，
    /// 条件里核对打的是机械、且打出方场上还站着振荡机（光环活着它就一定在场）——
    /// 所以对面打机械不动它。手里同时有十几张机械时也都显示 -1，但只有打出的第一张享受到
    /// （和游戏里「下一个」附魔转移的表现一致）。两边各有一台振荡机时，对面的机械也会撤掉
    /// 我方的光环（条件从打出方单独看，分不出是哪一台）；极端局面，取近似。
    /// </summary>
    internal static class FrequencyOscillator
    {
        internal const int DbfId = 92249;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 927cf5bd0788）。
        [LeagueCard("ETC_106", 92249, Version = "927cf5bd0788")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1)) {
                    Condition = SelfCondition.IsRace(Race.MECHANICAL),
                    RemoveTrigger = (TriggerType.PLAY_MINION, new SelfCondition(played =>
                        played is ICharacter mech && mech.IsRace(Race.MECHANICAL)
                        // 打出的这张不算自己：振荡机本身就是机械，排除它，光环才不会在出场那一次就被自己撤掉。
                        && mech.Controller.BoardZone.Interactable.Any(m => m.Card.AssetId == DbfId && m != mech)))
                }
            };
        }
    }
}
