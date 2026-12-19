using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 希望圣契（BT_024，dbf 56554）：9 费圣骑士史诗法术，神圣学派，圣契牌族。卡表文本「恢复#8点生命值。
    /// 召唤一个8/8并具有<b>嘲讽</b>和<b>圣盾</b>的守卫。」
    /// 规则出处（Hearthstone Wiki 的 Libram of Hope 页，2026-12-19 下载原页读过）：卡面「Restore #8 Health.
    /// Summon an 8/8 Guardian with Taunt and Divine Shield.」；补丁记录最后两条「Patch 20.0.0.77662 (2021-03-25):
    /// Spell school is now Holy (previously: no spell school).」「Patch 17.0.0.44222 (2020-03-26): Added.」；页面
    /// 没有备注一节，wiki 标签有 Targeted。
    /// 「恢复#8点生命值」要目标，目标不限己方（上游「Restore #6 Health」的圣光 CS2_089 出牌要求只有
    /// REQ_TARGET_TO_PLAY，目标可以是任何角色）；#8 是卡面的 8，不吃法术伤害。两个效果按卡面先后：先治疗，
    /// 再召唤守卫（远古守卫 BT_024t，8/8，嘲讽和圣盾都在定义标签里）——场上满时治疗照走、召唤落空
    /// （SummonTask 场满返回 STOP，包一层条件，不挡后面的任务；被诅咒的流浪者 BT_703 同一条路）。
    /// 圣契牌族在文件里申报（FamilyRules.Declare，标签 1546，卡表行里不带），奥尔多的侍从 BT_020 一线的
    /// 减费光环管得到它。
    /// </summary>
    internal static class LibramOfHope
    {
        internal const int DbfId = 56554;

        [LeagueCard("BT_024", DbfId, Version = "288f6b75cdd8")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            FamilyRules.Declare(card, CardFamily.Libram);     // 圣契：标签 1546，卡表的行里不带，在这里申报（E21）
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new HealTask(8, EntityType.TARGET),
                    ComplexTask.Conditional(
                        new SelfCondition(p => p.Controller != null && !p.Controller.BoardZone.IsFull),
                        new SummonTask("BT_024t", SummonSide.DEFAULT)))
            };
        }

        // 远古守卫（BT_024t，dbf 57471）：8 费 8/8 的随从，嘲讽和圣盾在定义标签里，白板，没有行为。
        [LeagueCard("BT_024t", 57471, Version = "d1735efe4f90")]
        internal static void ConfigureGuardian(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }
    }
}
