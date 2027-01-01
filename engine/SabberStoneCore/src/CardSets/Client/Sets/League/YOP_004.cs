// 铁锈特使拉斯维克斯的亡语和九种终极传说随从的效果。
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 铁锈特使拉斯维克斯（YOP_004，dbf 61942）：5 费 5/4 的术士传说随从，恶魔。卡表文本「亡语：随机将三张终极传说随从牌洗入你的牌库。」
    /// 规则出处（Hearthstone Wiki 的 Envoy Rustwix 页，2026-12-14 下载原页读过）：卡面「Deathrattle: Shuffle 3 random Prime
    /// Legendary minions into your deck.」（20.0 的改动只是措辞一致）；「终极传说随从」就是外域的九张 Prime（外域故事线的
    /// 进化形态，页面的 Wiki tags 与九张的关键字一一对应）；页面没有备注一节。恶魔在定义标签里。
    /// 三张各从九张 Prime 的固定池里随机取（固定九张，直接随机；离线池的清单只收可收集的卡，Prime 不在里面），洗进牌库。
    /// 九张 Prime 的行为都在本文件里（一张卡的衍生写在自己的文件里）；它们是衍生物、不进对手池，各带各的 proof 断言。
    /// 洗入走 Generic.ShuffleIntoDeck（案卷书虫同一条路）。
    /// </summary>
    internal static partial class EnvoyRustwix
    {
        internal const int DbfId = 61942;

        private static readonly string[] Primes =
        {
            "BT_019t", "BT_028t", "BT_109t", "BT_123t", "BT_136t", "BT_197t", "BT_210t", "BT_309t", "BT_713t"
        };

        [LeagueCard("YOP_004", DbfId, Version = "57c049bca00c")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                DeathrattleTask = new CustomTask((game, controller, source, target, stack) => {
                    // 九张 Prime 是固定的：不走离线池（清单只收可收集的卡，Prime 是衍生物，池里没有），直接随机取。
                    for (int i = 0; i < 3; i++)
                    {
                        string pick = Primes[game.Random.Next(Primes.Length)];
                        game.OnRandomHappened(true);
                        Generic.ShuffleIntoDeck(controller, source, Entity.FromCard(controller, Cards.FromId(pick)));
                    }
                })
            };
        }

        // 莫古尔戈 Prime（BT_019t，dbf 57478）：8 费 6/3 传说。「Divine Shield Battlecry: Summon 4 random Murlocs. Give them Divine Shield.」
        // 战吼的池是「任意随从种族=鱼人」（整个狂野池，按本衍生卡登记）；召唤的每只直接点亮神圣护盾。
        [OfflinePool("BT_019t", 57478)]
        internal static PoolRequirement[] DeclareMurgurglePools() => new[] {
            new PoolRequirement("any-murloc", OfflinePoolFilter.Random(type: CardType.MINION, race: Race.MURLOC),
                new[] { "NEUTRAL" }, destination: PoolDestination.Summon)
        };

        // 私有标签：对手回合的无法选中（ELUSIVE，卡表 1211）。
        private static readonly GameTag Elusive = (GameTag)1211;
    }
}
