using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Actions;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 涂粉取证师（REV_378，dbf 79784）：3 费 3/4 的中立普通随从，卡表文本「战吼：下个回合你的对手随从牌的
    /// 法力值消耗增加（1）点。」
    /// 规则出处（Hearthstone Wiki 的 Forensic Duster 页，2026-12-20 下载原页读过）：卡面「Battlecry: Your
    /// opponent's minions cost (1) more next turn.」；页面没有备注一节（「next turn」的到期时机页面没有裁定），
    /// 补丁记录只有「Patch 24.0.0.145077 (2022-07-26): Added」（另有一张 Core 版，联赛按狂野的原版实现）；按卡面实现。
    /// 税走 EnemySpellTax（异教低阶牧师 SCH_713、音箱践踏者 JAM_034 共用的那套）：税附魔掸粉
    /// （REV_378e，dbf 85056，「Your minions cost (1) more this turn.」）挂在施法者身上，OP_HAND 光环打在
    /// 对手的手牌区，只看随从牌（IsMinion——法术不受影响），对手自己的回合结束时撤掉（RemoveTrigger
    /// TURN_END + IsOpTurn：施法者不是当前玩家的那个回合结束就是到期点，正好是「下个回合」的末尾，
    /// 对手的额外回合也只吃一轮）。光环跟着手牌区走：战吼之后才进对手手牌的随从牌同样加 1 费。
    /// 注意没有直接用 EnemySpellTax.ConfigureTax——那份把光环限定在法术上（IsSpell），这里按卡面只看随从，
    /// 结构照抄 CORE 异教低阶牧师（Sets/CORE/NeutralA/CultNeophyte.cs）的税附魔。
    /// 税附魔的一行（REV_378e，fp 23b2967719e8）已在 facts/league/tokens.txt（2026-12-20），
    /// 并在 LeagueCards 登记 register(TaxDbfId, TaxId, ConfigureTax)。
    /// </summary>
    internal static class ForensicDuster
    {
        internal const int DbfId = 79784;
        internal const string TaxId = "REV_378e";

        [LeagueCard("REV_378", DbfId, Version = "f2ac47f9a2fa")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) =>
                EnemySpellTax.Apply(g, c, (IPlayable)s, TaxId)) };
        }

        // 税附魔 掸粉（REV_378e）：对手的随从牌加 1 费，对手自己的回合结束到期（法术不受影响）。
        // Restless（GIL_203 责难同一条路）：战吼之后才进对手手牌的随从牌同样要吃税——
        // OP_HAND 光环不 Restless 就只在挂上那一刻扫一遍，后进手牌的牌不受影响（PITFALLS 的 GIL_203）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 23b2967719e8）。
        [LeagueCard("REV_378e", 85056, Version = "23b2967719e8")]
        internal static void ConfigureTax(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Aura = new Aura(AuraType.OP_HAND, Effects.AddCost(1)) {
                Condition = SelfCondition.IsMinion,
                RemoveTrigger = (TriggerType.TURN_END, SelfCondition.IsOpTurn),
                Restless = true } };
        }
    }
}
