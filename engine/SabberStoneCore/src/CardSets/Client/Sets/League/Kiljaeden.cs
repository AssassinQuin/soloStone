using SabberStoneCore.Enchants;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 基尔加丹（GDB_145）：「战吼：将你的牌库替换成一座无尽的恶魔传送门。每个回合，这些恶魔都会
    /// 额外获得+2/+2。」战吼把牌库里不是恶魔的牌逐张经 ChangeEntity 换成随机的恶魔随从（离线池按
    /// 装牌目的取），恶魔不动；「无尽的传送门」近似成「牌库还是那么多张、全是恶魔」——引擎没有
    /// 无限牌库的机制，抽完就没有了。成长走自己的回合开始触发：牌库里的每张恶魔挂一张长力附魔
    /// （GDB_145e2「军团之力」+2/+2），卡牌实体身上的攻击/生命附魔在它被打出来时原样带进随从。
    /// 基尔加丹的传送门（GDB_145e，文本里的传送门标记）只是客户端展示，引擎侧没有对应的独立牌，不登记。
    /// </summary>
    internal static class Kiljaeden
    {
        internal const int DbfId = 112361;
        internal const int GrowthEnchantDbfId = 112363;
        internal const string GrowthEnchantId = "GDB_145e2";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 d2e700199e5e）。
        [LeagueCard("GDB_145", 112361, Version = "d2e700199e5e")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = new CustomTask(ReplaceDeck),
                Trigger = new Trigger(TriggerType.TURN_START) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask(GrowDemons)
                }
            };
        }

        // 军团之力（GDB_145e2）：属性值提高——+2/+2 由挂它的次数累加。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 7ac6637fbb8f）。
        [LeagueCard("GDB_145e2", 112363, Version = "7ac6637fbb8f")]
        internal static void ConfigureGrowthEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) };
        }

        // 战吼：牌库里不是恶魔的牌换成随机恶魔随从。
        private static void ReplaceDeck(Game game, Controller controller, IEntity source,
            IPlayable target, TaskStack stack)
        {
            var demons = Cards.RandomPool(game, PoolDestination.Deck, (IPlayable)source)
                .All.Where(c => c.Type == CardType.MINION && c.IsRace(Race.DEMON)).ToArray();
            if (demons.Length == 0) return;
            foreach (var card in controller.DeckZone.Where(c => !c.Card.IsRace(Race.DEMON)).ToArray())
                Generic.ChangeEntityBlock(controller, card, demons[game.Random.Next(demons.Length)], true);
        }

        // 每个自己的回合开始：牌库里的每张恶魔再挂一张 +2/+2。
        private static void GrowDemons(Game game, Controller controller, IEntity source,
            IPlayable target, TaskStack stack)
        {
            var enchant = Cards.FromId(GrowthEnchantId);
            foreach (var card in controller.DeckZone.Where(c => c.Card.IsRace(Race.DEMON)).ToArray())
                Generic.AddEnchantmentBlock(game, enchant, (IPlayable)source, card);
        }
    }
}
