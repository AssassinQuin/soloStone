using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 征战平原（AV_661，dbf 72549）：2 费恶魔猎手法术（奥特兰克的决裂）。「你的随从拥有+1攻击力。持续3回合。」
    /// 计时光环法术，走引擎的 AuraSpellRules.Declare（十字军光环 CrusaderAura 同一条路）：法术待在奥秘区
    /// 三个自己的回合结束（打出的那回合算第一个），到期进墓地，光环随散；在场时友方随从全体 +1 攻击
    /// （AuraType.BOARD，Effects.Attack_N(1)，光环跟着随从进场/退场自动更新）。
    /// 卡表行不带光环法术标签（3429），这里按卡面补上——Declare 要求它（同 CrusaderAura）。
    /// 规则来源：hearthstone.wiki.gg 的 Field of Strife 词条（2026-12-20 读取）：卡面之外没有
    /// Rulings/Notes 节（词条带 OBJECTIVE_PROGRESS_TOTAL=3 / OBJECTIVE_AURA=1，与计时光环的三个回合一致），
    /// 「持续3回合」的计时照引擎计时光环的默认（我方回合结束时跳，打出的回合算第一个）。
    /// </summary>
    internal static class FieldOfStrife
    {
        // 引擎用标签 3429 认「光环法术」（Spell.IsAura），计时光环的登记也要求它（CrusaderAura 同一处）。
        private const GameTag AuraSpellTag = (GameTag)3429;

        [LeagueCard("AV_661", 72549, Version = "f00a83030bb7")]
        internal static void Configure(Card card)
        {
            card.Tags[AuraSpellTag] = 1;
            // Declare 自己设 Implemented / ExcludeFromLegacyRandomPools、建计时触发并装上光环。
            AuraSpellRules.Declare(card, aura: new Aura(AuraType.BOARD, Effects.Attack_N(1)));
        }
    }
}
