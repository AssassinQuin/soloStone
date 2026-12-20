using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 吞噬魔法（BT_490，dbf 58452）：1 费暗影法术（恶魔猎手，外域的灰烬）。
    /// 「<b>沉默</b>一个敌方随从。<b>流放：</b>抽一张牌。」
    /// 出牌条件（要一个敌方随从目标，同月光射线 Moonbeam 的三条 PlayReq）；目标沉默走引擎的
    /// SilenceTask(TARGET)。流放成立与否是引擎自己的判定（OutcastRules.PlayedFromEdge，
    /// 打出时 PlayCard.Capture 记下手牌两端，希希集战吼 TOY_401t 同一条路），成立时 DrawTask 抽一张。
    /// 规则来源：hearthstone.wiki.gg 的 Consume Magic 词条（2026-12-20 读取）：没有 Rulings/Notes 节，
    /// 只有补丁记录（22.2.0 起法术学派定为暗影，与卡表行 1635=6 一致）。
    /// </summary>
    internal static class ConsumeMagic
    {
        [LeagueCard("BT_490", 58452, Version = "ac3f20f5881a")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 } });
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new SilenceTask(EntityType.TARGET),
                    ComplexTask.Conditional(new SelfCondition(p => OutcastRules.PlayedFromEdge(p)), new DrawTask()))
            };
        }
    }
}
