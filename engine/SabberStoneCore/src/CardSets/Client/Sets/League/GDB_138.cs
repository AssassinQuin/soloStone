using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 神性圣契（GDB_138，dbf 111647）：4 费的圣骑士史诗法术，神圣学派，圣契。卡表文本「使一个随从获得+3/+3。如果此牌法力值消耗为（0）点，在你的回合结束时，将此牌移回你的手牌。」
    /// 规则出处（Hearthstone Wiki 的 Libram of Divinity 页，2026-12-13 下载原页读过）：卡面「Give a minion +3/+3. If this costs (0),
    /// return this to your hand at the end of your turn.」；页面的完整标签是「CLASS=5 COST=4 RARITY=4 CARDTYPE=5 1546=1 COLLECTIBLE=1
    /// SPELL_SCHOOL=5」；补丁记录是「Patch 31.0.0.210009 (2024-10-29): Added.」，Bug fixes 里「2024-12-05: Fixed a bug where either
    /// player getting a Libram of Divinity to 0 mana caused animations to play slowly.」。页面没有备注一节。
    /// 效果要一个随从当目标，挂 GDB_138e。结算的时刻费用让剩下的法力值是 0（KeywordRules.Finale，同终场），就再给自己挂 GDB_138e2：
    /// 它的触发器在自己回合结束时把一张神性圣契放进手牌、然后撤掉自己（RemoveAfterTriggered，写法同处理证据 REV_507e）。
    /// 卡表里 GDB_138e2 的文本是「At the end of your turn, get a Libram of Divinity.」。
    /// </summary>
    internal static class LibramOfDivinity
    {
        internal const string Buff = "GDB_138e";
        internal const string Return = "GDB_138e2";

        [LeagueCard("GDB_138", 111647, Version = "8bb78021152d")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            FamilyRules.Declare(card, CardFamily.Libram);
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                new AddEnchantmentTask(Buff, EntityType.TARGET).Process(g, c, s, t, k);
                if (KeywordRules.Finale(c)) new AddEnchantmentTask(Return, EntityType.CONTROLLER).Process(g, c, s, null, k);
            }) };
        }

        // 神圣学识（GDB_138e，dbf 111649，神性圣契的附魔）：卡表文本「+3/+3.」
        [LeagueCard("GDB_138e", 111649, Version = "7883e5291502")]
        internal static void ConfigureBuff(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(3), Effects.Health_N(3)) };
        }

        // 神性圣契（GDB_138e2，dbf 115363，回手的载体）：自己回合结束时手牌里加一张神性圣契，然后撤掉。
        [LeagueCard("GDB_138e2", 115363, Version = "9f39903d99a8")]
        internal static void ConfigureReturn(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END) {
                RemoveAfterTriggered = true, SingleTask = new AddCardTo("GDB_138", EntityType.HAND) } };
        }
    }
}
