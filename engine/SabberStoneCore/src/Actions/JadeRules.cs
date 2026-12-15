using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// 青玉魔像（Jade Golem）：每个玩家一个「这局已经召唤过几只」的计数器；召唤时计数先加一，魔像的费用、攻击、生命都等于计数。
    /// 规则出处（Hearthstone Wiki 的 Jade Golem 页，2026-12-14 下载原页读过）：
    /// Notes：「The Jade Golem's cost, stats and art are determined upon summoning, depending on how many Jade Golems
    /// the player has already summoned that match.」「The first Jade Golem summoned is a 1 mana 1/1.」——计数按玩家算、
    /// 全局有效（复生、复活出来的也接着长）。
    /// 卡表的衍生行只有 CFM_712_t01（1/1）等四行，中间的尺寸没有行：实体照 t01 的定义建，数值在入场前写进标签
    /// （SummonTask 自己也是这么发 ZONE/DISPLAYED_CREATOR 的；召唤物的数值要先于召唤给齐，见 PITFALLS）。
    /// 引擎代码不点名卡牌 ID：衍生物的 ID 由每张青玉卡在自己的文件里传进来（JadeRules.SummonJadeGolem 的参数），
    /// 本文件只管计数和尺寸。满场时不召唤、计数也不动（没有魔像入场，下一只还是原尺寸——页面上没有备注，照「召唤过才长」的最直接读法）。
    /// </summary>
    internal static class JadeRules
    {
        // 本局每只青玉魔像的计数，记在玩家身上；34810–34813 被 GameCountersRules 用掉，这里取下一个空位。
        internal const GameTag JadeGolemCount = (GameTag)34814;

        /// <summary>召唤下一只青玉魔像：计数先加一，再按计数给数值。满场时什么都不做（计数不动），返回 null。</summary>
        internal static Minion SummonJadeGolem(Controller controller, IEntity source, string golemCardId, int position = -1)
        {
            if (controller.BoardZone.IsFull) return null;
            int value = controller[JadeGolemCount] + 1;
            controller[JadeGolemCount] = value;
            var golem = (Minion)Entity.FromCard(controller, Cards.FromId(golemCardId),
                new EntityData
                {
                    { GameTag.COST, value },
                    { GameTag.ATK, value },
                    { GameTag.HEALTH, value },
                    { GameTag.DISPLAYED_CREATOR, source.Id },
                });
            // 数值要先于召唤给齐（PITFALLS）：EntityData 只落了 ZONE 一类，数值这里直接写进实体标签。
            golem[GameTag.COST] = value;
            golem[GameTag.ATK] = value;
            golem[GameTag.HEALTH] = value;
            Generic.SummonBlock(controller.Game, golem, position, source);
            return golem;
        }
    }
}
