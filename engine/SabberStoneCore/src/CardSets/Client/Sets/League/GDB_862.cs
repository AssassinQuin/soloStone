using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 星系远征军（GDB_862，dbf 111182）：7 费 3/9 的中立稀有随从。卡表文本「嘲讽。亡语：随机获取两张神圣法术牌，其法力值消耗减少（3）点。」
    /// 规则出处（Hearthstone Wiki 的 Galactic Crusader 页，2026-12-14 下载原页读过）：卡面「Taunt Deathrattle: Get two random
    /// Holy spells. They cost (3) less.」；补丁记录里没有卡面改动；页面没有备注一节。嘲讽在定义标签里。
    /// 两张各从「神圣法术」池里随机取（法术学派=神圣，引擎的离线池，整个狂野范围；池按本卡登记），进手牌后每张永久减 3 费
    /// （CostRules.AddModifier，公诉人法槌同一条路）。「获取」是置入手牌：满手牌按引擎的手牌上限路径烧掉。
    /// </summary>
    internal static class GalacticCrusader
    {
        internal const int DbfId = 111182;

        [OfflinePool("GDB_862", DbfId)]
        internal static PoolRequirement[] DeclarePools() => new[] {
            // 法术学派的数字照 hearthstone 包的 SpellSchool（NONE 0、ARCANE 1、FIRE 2、FROST 3、NATURE 4、HOLY 5、SHADOW 6、FEL 7）。
            new PoolRequirement("holy-spells", OfflinePoolFilter.Random(type: CardType.SPELL, spellSchool: 5),
                new[] { "NEUTRAL" }, destination: PoolDestination.Hand)
        };

        [LeagueCard("GDB_862", DbfId, Version = "97432081fabd")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                DeathrattleTask = new CustomTask((game, controller, source, target, stack) => {
                    var context = new EffectContext(game, controller.Id, source.Id, target?.Id, stack);
                    for (int i = 0; i < 2; i++)
                    {
                        Card pick = context.PickRandomCard(OfflinePoolFilter.Random(type: CardType.SPELL, spellSchool: 5),
                            recipeDbfId: DbfId);
                        if (pick == null) continue;
                        var spell = (IPlayable)Entity.FromCard(controller, pick);
                        Generic.AddHandPhase.Invoke(controller, spell);
                        CostRules.AddModifier((Playable)spell, EffectOperator.SUB, 3);
                    }
                })
            };
        }
    }
}
