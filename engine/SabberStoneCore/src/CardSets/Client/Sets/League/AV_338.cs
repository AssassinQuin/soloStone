using System.Collections.Generic;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Triggers;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 坚守桥梁（AV_338，dbf 70260）：3 费圣骑士普通法术，神圣学派。卡表文本「使一个随从获得+2/+1和<b>圣盾</b>。
    /// 直到回合结束，使其获得<b>吸血</b>。」
    /// 规则出处（Hearthstone Wiki 的 Hold the Bridge 页，2026-12-19 下载原页读过）：卡面「Give a minion +2/+1 and Divine
    /// Shield. It gains Lifesteal until end of turn.」；补丁记录只有一条「Patch 22.0.0.126807 (2021-11-30): Added.」；
    /// 页面没有备注一节，wiki 标签有 Targeted。
    /// 「一个随从」不限己方（和圣疗 blessings 同一读法，上游「Give a minion +4/+4」的出牌要求只有
    /// REQ_TARGET_TO_PLAY 加 REQ_MINION_TARGET），打在敌方随从上也可以。+2/+1 是卡表里的附魔 AV_338e；
    /// 圣盾是一次性点亮标签（血骑士领袖莉亚德琳 RLK_924 同一条路）；「直到回合结束」的吸血是卡表里的附魔
    /// AV_338e2，卡表行自带 TAG_ONE_TURN_EFFECT（338），回合结束随一回合效果整个撤走（文件里再点亮一次，
    /// 行在就不依赖）。
    /// </summary>
    internal static partial class HoldTheBridge
    {
        internal const int DbfId = 70260;

        [LeagueCard("AV_338", DbfId, Version = "867c0b5df438")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new AddEnchantmentTask("AV_338e", EntityType.TARGET),
                    new ApplyEffectTask(EntityType.TARGET, new Effect(GameTag.DIVINE_SHIELD, EffectOperator.SET, 1)),
                    new AddEnchantmentTask("AV_338e2", EntityType.TARGET))
            };
        }
    }
}
