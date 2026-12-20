using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 邪能学说（SCH_702，dbf 59726）：「复制你手牌中法力值消耗最低的恶魔牌。流放：使这两张恶魔牌
    /// 获得 +1/+1。」手牌里没有恶魔牌时什么也不发生；手牌满了复制进不去，只结算已有部分。
    /// 复制是原牌同卡的新实体。流放（OutcastRules.PlayedFromEdge，引擎自己的流放判定）成立时给
    /// 复制和原牌各挂一张 +1/+1 的邪说倾向（SCH_702e）——手牌里的随从带着附魔进场，攻血随之生效。
    /// </summary>
    internal static class Felosophy
    {
        internal const int DbfId = 59726;
        internal const int BuffDbfId = 60209;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 dd65f13f74e7）。
        [LeagueCard("SCH_702", 59726, Version = "dd65f13f74e7")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask(Resolve) };
        }

        private static void Resolve(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var demons = controller.HandZone.Where(p => p.Card.IsRace(Race.DEMON)).ToArray();
            if (demons.Length == 0) return;
            int lowest = demons.Min(p => p.Card.Cost);
            var tied = demons.Where(p => p.Card.Cost == lowest).ToArray();
            var original = tied[game.Random.Next(tied.Length)];
            var copy = Entity.FromCard(controller, original.Card, new EntityData {
                [GameTag.DISPLAYED_CREATOR] = source.Id });
            Generic.AddHandPhase(controller, copy);
            if (OutcastRules.PlayedFromEdge(source as IPlayable))
                foreach (var demon in new[] { original, copy })
                    new AddEnchantmentTask("SCH_702e", EntityType.TARGET).Process(game, controller, source, demon, stack);
        }
    }

    /// <summary> 邪说倾向（SCH_702e）：「+1/+1」（流放时的增益附魔）。</summary>
    internal static class FelosophyBuff
    {
        internal const int DbfId = 60209;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 e345c95e8c09）。
        [LeagueCard("SCH_702e", 60209, Version = "e345c95e8c09")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
        }
    }
}
