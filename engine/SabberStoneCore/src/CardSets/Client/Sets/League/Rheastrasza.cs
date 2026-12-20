using System.Linq;
using SabberStoneCore.Actions;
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
    /// 瑞亚丝塔萨（WW_824）：「战吼：如果你的套牌里没有相同的牌，则召唤纯净龙巢。」
    /// 问的是开局那副牌表（Controller.DeckCards，开局就在的牌），不是现在剩下的牌库；
    /// 两张重印版算同一张（CardIdentity，同泽弗里斯的 IsNoDupeInDeck 的比法）。没有重复就召唤衍生随从 WW_824t。
    /// 纯净龙巢（WW_824t）：0/1，不可被指定（卡表里的 UNTOUCHABLE 标签，引擎自己处理：占格、不能攻击、不被指定）。
    /// 「在你的回合开始时，发现一张龙牌，其法力值消耗减少（4）点」：回合开始的触发，发现走引擎的 DiscoverTask（龙），
    /// 选中进手牌后挂衍生附魔 WW_824e；手牌满时进不了手牌，不挂。
    /// </summary>
    internal static class Rheastrasza
    {
        internal const int DbfId = 101055;
        internal const int NestDbfId = 101056;
        internal const int HatchedDbfId = 109375;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 c55012be0849）。
        [LeagueCard("WW_824", 101055, Version = "c55012be0849")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = new CustomTask((g, c, s, t, k) => {
                    if (StartedWithNoDuplicates(c))
                        new SummonTask(SummonSide.DEFAULT, Cards.FromId("WW_824t")).Process(g, c, s, t, k);
                })
            };
        }

        // 开局的牌表里没有两张是同一张牌：DeckbuildingRules.StartedWithNoDuplicates。
        private static bool StartedWithNoDuplicates(Controller controller) => DeckbuildingRules.StartedWithNoDuplicates(controller);

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 eaaa4dab405d）。
        [LeagueCard("WW_824t", 101056, Version = "eaaa4dab405d")]
        internal static void ConfigureNest(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.TURN_START) {
                    SingleTask = new DiscoverTask(DiscoverType.DRAGON, Hatch)
                }
            };
        }

        // 发现选中的龙进了手牌才减费。
        private static readonly ISimpleTask Hatch = new CustomTask((g, c, s, t, k) => {
            if (t != null && t.Zone == c.HandZone)
                Generic.AddEnchantmentBlock(g, Cards.FromId("WW_824e"), (IPlayable)s, t);
        });

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 e4b2bffe608b）。
        [LeagueCard("WW_824e", 109375, Version = "e4b2bffe608b")]
        internal static void ConfigureHatched(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(4)) };
        }
    }
}
