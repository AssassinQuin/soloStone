// 粉笔美术家（TOY_388）：4 费 4/3 牧师随从，战吼抽一张随从牌，把它变形为随机传说随从（保留其原始属性值和法力值消耗）。
using SabberStoneCore.Enchants;
// 挂钩点：Power.PowerTask 的 ComplexTask——抽随从走引擎的 DrawMinionTask（牌库里随机一张随从进手），
// 变形走 Generic.ChangeEntityBlock；传说池走 Cards.RandomPool 按 RARITY 过滤 + game.OnRandomHappened。
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 粉笔美术家（TOY_388，dbf 103566）：4 费 4/3 牧师史诗随从，「战吼：抽一张随从牌，将其变形成为随机
    /// 传说随从牌（保留其原始属性值和法力值消耗）。」。
    /// 规则出处：wiki 缓存（private/wiki-cache/TOY_388.txt）只有 infobox——Battlecry、Put into hand、
    /// Replace、Set cost、Set attack、Set health，refTags Random/Rarity-related；页面无 Rulings，
    /// 按卡面文本实现。读法：「保留其原始属性值和法力值消耗」按抽到的那张随从的印刷攻血与费用读
    /// （卡面上的数值，buff 不带过去），写回手法同 DiscoverRealRules.CopyDisplay；牌库里没有随从时
    /// 战吼只空过（DrawMinionTask 抽不到就返回，变形不发生）。
    /// </summary>
    internal static class ChalkArtist
    {
        [LeagueCard("TOY_388", 103566, Version = "5fdeae192be1")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power
            {
                PowerTask = ComplexTask.Create(
                    new DrawMinionTask(Race.INVALID, 1, addToStack: true),
                    new CustomTask(ReplaceDrawnMinion))
            };
        }

        // 抽到的随从变形为随机传说随从，攻血与费用写回抽到那张的印刷值。
        private static void ReplaceDrawnMinion(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (stack.Playables == null || stack.Playables.Count == 0) return;
            IPlayable drawn = stack.Playables[0];
            Card original = drawn.Card;
            Card[] pool = Cards.RandomPool(game, PoolDestination.Transform, source).All
                .Where(c => c.Type == CardType.MINION && c.Rarity == Rarity.LEGENDARY && c.Implemented).ToArray();
            if (pool.Length == 0) return;
            Card pick = pool[game.Random.Next(pool.Length)];
            game.OnRandomHappened(true);
            Generic.ChangeEntityBlock(controller, drawn, pick, true);
            drawn.Cost = original.Cost;
            if (drawn is Minion minion)
            {
                minion.AttackDamage = original[GameTag.ATK];
                minion.BaseHealth = original[GameTag.HEALTH];
            }
        }
    }
}
