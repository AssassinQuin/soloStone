using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;


namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 十字军光环（LEG_TTN_908）：「每当一个友方随从攻击时，使其获得+2/+1。持续3回合。」
    /// 是「留在场上、按回合数到期」的光环法术：走引擎的计时光环（AuraSpellRules.Declare，默认 3 个自己的回合结束时到期，
    /// 打出的那回合算第一个）。它待在奥秘区里（AuraSpellRules.Install），到期进墓地。
    /// 「友方随从攻击时」是挂在它身上的 ATTACK 触发（来源限定本方随从），和计时的回合结束触发并成一个 MultiTrigger。
    /// 给出去的 +2/+1 是永久的，光环到期不收回。
    /// </summary>
    internal static class CrusaderAura
    {
        internal const int DbfId = 130586;

        // 引擎用标签 3429 认「光环法术」（Spell.IsAura），计时光环的登记也要求它；卡表不带这个标签，这里按卡面补上。
        private const GameTag AuraSpellTag = (GameTag)3429;

        private static readonly Trigger OnFriendlyMinionAttacks = new Trigger(TriggerType.ATTACK) {
            TriggerSource = TriggerSource.MINIONS,
            SingleTask = new ApplyEffectTask(EntityType.TARGET, Effects.Attack_N(2), Effects.Health_N(1))
        };

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 a06a14cd77d3）。
        [LeagueCard("LEG_TTN_908", 130586, Version = "a06a14cd77d3")]
        internal static void Configure(Card card)
        {
            card.Tags[AuraSpellTag] = 1;
            AuraSpellRules.Declare(card);
            card.Implemented = true;
            // Declare 建好的是计时的那个触发；攻击触发和它并在一起，光环在场上时两个都活着。
            card.Power.Trigger = new MultiTrigger(card.Power.Trigger, OnFriendlyMinionAttacks);
        }
    }
}
