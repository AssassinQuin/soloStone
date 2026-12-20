using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 挖掘宝藏（TOY_510）：「抽一张随从牌。如果是海盗牌，获取一张幸运币。」
    /// 从牌库里随机抽一张随从（EffectContext.DrawWhere）；看的是抽到那张牌的种族，抽到手牌满被烧掉也算抽到。
    /// 幸运币走引擎的加牌任务（AddCardTo，GAME_005）。
    /// </summary>
    internal static class DigForTreasure
    {
        internal const int DbfId = 103341;
        private const string Coin = "GAME_005";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 096296472e13）。
        [LeagueCard("TOY_510", 103341, Version = "096296472e13")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                var context = new EffectContext(game, controller.Id, source.Id, target?.Id, stack);
                IPlayable drawn = context.DrawWhere(p => p.Card.Type == CardType.MINION);
                if (drawn != null && drawn.Card.IsRace(Race.PIRATE)) context.AddToHand(Coin);
            }) };
        }
    }
}
