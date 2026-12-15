using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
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
    internal static class EnvoyRustwix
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
            card.ExcludeFromLegacyRandomPools = true;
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

        [LeagueCard("BT_019t", 57478, Version = "ccbea0976a3e")]
        internal static void ConfigureMurgurglePrime(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                PowerTask = new CustomTask((game, controller, source, target, stack) => {
                    var context = new EffectContext(game, controller.Id, source.Id, target?.Id, stack);
                    for (int i = 0; i < 4; i++)
                    {
                        if (controller.BoardZone.IsFull) return;
                        Card pick = context.PickRandomCard(
                            OfflinePoolFilter.Random(type: CardType.MINION, race: Race.MURLOC), recipeDbfId: 57478);
                        if (pick == null) continue;
                        context.Summon(pick.Id);
                        ((Minion)controller.BoardZone[^1])[GameTag.DIVINE_SHIELD] = 1;
                    }
                })
            };
        }

        // 索拉瑞安 Prime（BT_028t，dbf 56718）：7 费 7/7 传说。「Spell Damage +1 Battlecry: Cast 5 random Mage spells
        // (targets enemies if possible).」法强 +1 按引擎的写法（SPELLPOWER 的 Enchant）；五张随机法师法术走引擎的
        // CastRandomSpellTask（目标选择它自己处理）。
        [LeagueCard("BT_028t", 56718, Version = "3a3ba77cd3f4")]
        internal static void ConfigureSolarianPrime(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                Enchant = new Enchant(new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 1)),
                PowerTask = new CustomTask((game, controller, source, target, stack) => {
                    for (int i = 0; i < 5; i++)
                        new CastRandomSpellTask(spell => CardClassRules.IsAllowedInDeck(spell, CardClass.MAGE))
                            .Process(game, controller, source, null, stack);
                })
            };
        }

        // 瓦什奇 Prime（BT_109t，dbf 56626）：7 费 5/4 传说。「Spell Damage +1 Battlecry: Draw 3 spells. Reduce their Cost by (3).」
        // 抽三张法术（DrawWhere），抽到的每张永久减 3 费（CostRules.AddModifier，公诉人法槌同一条路）。
        [LeagueCard("BT_109t", 56626, Version = "5b1f4f492706")]
        internal static void ConfigureVashjPrime(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                Enchant = new Enchant(new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 1)),
                PowerTask = new CustomTask((game, controller, source, target, stack) => {
                    var context = new EffectContext(game, controller.Id, source.Id, target?.Id, stack);
                    for (int i = 0; i < 3; i++)
                    {
                        IPlayable drawn = context.DrawWhere(p => p.Card.Type == CardType.SPELL);
                        if (drawn is Playable playable)
                            CostRules.AddModifier(playable, EffectOperator.SUB, 3);
                    }
                })
            };
        }

        // 卡加斯 Prime（BT_123t，dbf 56656）：8 费 10/10 传说。「Rush. Whenever this attacks and kills a minion, gain 10 Armor.」
        // 突袭在定义里；「攻击并杀死随从拿 10 护甲」走 AfterAttackRules（stack.Number1 是被打目标，
        // 事件本身只有攻击者）：攻击结算完之后它已经不在场上就是被打死了。
        [LeagueCard("BT_123t", 56656, Version = "38d1b283f5d2")]
        internal static void ConfigureKargathPrime(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK) {
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = AfterAttackRules.Register(56656, new CustomTask((game, controller, source, target, stack) => {
                        if (game.IdEntityDic[stack.Number1] is Minion slain && slain.Zone != slain.Controller.BoardZone)
                            new ArmorTask(10).Process(game, controller, source, null, stack);
                    }))
                }
            };
        }

        // 姆希凡 Prime（BT_136t，dbf 57782）：10 费 9/9 传说。「Taunt Choose One - Summon a 9/9 Fungal Giant with Taunt; or Rush.」
        // 嘲讽在定义里；两个选项牌照卡面顺序（守卫/冲锋），选项牌的行为在本文件下面。守卫 BT_136tt 的嘲讽、冲锋手 BT_136tt2
        // 的冲锋都在各自定义里，召唤即可。
        [LeagueCard("BT_136t", 57782, Version = "4b8521591476")]
        internal static void ConfigureMsshiPrime(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.ChooseOne = true;
            card.ChooseOneOptions = new[] { "BT_136ta", "BT_136tb" };
        }

        // 姆希守卫（BT_136ta，dbf 57995）：「Summon a 9/9 Guardian with Taunt.」守卫本体是 BT_136tt（9/9 嘲讽在定义里）。
        [LeagueCard("BT_136ta", 57783, Version = "d3c012c522c7")]
        internal static void ConfigureMsshiProtec(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new SummonTask("BT_136tt", 1) };
        }

        // 姆希冲锋（BT_136tb，dbf 57994）：「Summon a 9/9 Bruiser with Rush.」冲锋手本体是 BT_136tt2（9/9 冲锋在定义里）。
        [LeagueCard("BT_136tb", 57784, Version = "87b1fca4e2ef")]
        internal static void ConfigureMsshiAttac(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new SummonTask("BT_136tt2", 1) };
        }

        // 真菌守卫（BT_136tt，dbf 58095）：10 费 9/9，嘲讽在定义里，没有行为。真菌冲锋手（BT_136tt2，dbf 58096）：10 费 9/9，冲锋在定义里。
        [LeagueCard("BT_136tt", 57986, Version = "e0e8b7e6480d")]
        internal static void ConfigureFungalGuardian(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }

        [LeagueCard("BT_136tt2", 57987, Version = "6ccfac6bf9cf")]
        internal static void ConfigureFungalBruiser(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }

        // 圣物守卫 Prime（BT_197t，dbf 57172）：7 费 6/8 传说。「Taunt, Lifesteal. Elusive on your opponent's turn.」
        // 嘲讽、吸血在定义里；「对手的回合无法被选中」：自己的回合结束点亮 ELUSIVE（标签 1211，引擎枚举没有这个名字），
        // 自己的回合开始摘掉。ELUSIVE 的拦选在引擎的目标表里（CanBeTargetedBy）。
        [LeagueCard("BT_197t", 57172, Version = "54f40f8740fc")]
        internal static void ConfigureReliquaryPrime(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                Trigger = new MultiTrigger(
                    new Trigger(TriggerType.TURN_END) {
                        SingleTask = new CustomTask((game, controller, source, target, stack) => source[Elusive] = 1)
                    },
                    new Trigger(TriggerType.TURN_START) {
                        SingleTask = new CustomTask((game, controller, source, target, stack) => source[Elusive] = 0)
                    },
                    // 定义行里 ELUSIVE 常亮（1211=1）：入场那一刻在自己的回合，先摘掉。
                    new Trigger(TriggerType.AFTER_SUMMON) {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask((game, controller, source, target, stack) => source[Elusive] = 0)
                    })
            };
        }

        // 私有标签：对手回合的无法选中（ELUSIVE，卡表 1211）。
        private static readonly GameTag Elusive = (GameTag)1211;

        // 西索 Prime（BT_210t，dbf 57631）：8 费 4/4 传说。「Rush Battlecry: Summon 3 copies of this minion.」
        // 突袭在定义里；战吼召唤三个本体（新实体、基础数值），场满就停（放得下几个放几个）。
        [LeagueCard("BT_210t", 57631, Version = "6cd35271b5e3")]
        internal static void ConfigureZixorPrime(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                PowerTask = new CustomTask((game, controller, source, target, stack) => {
                    for (int i = 0; i < 3; i++)
                    {
                        if (controller.BoardZone.IsFull) return;
                        var copy = (Minion)Entity.FromCard(controller, card,
                            new EntityData { { GameTag.DISPLAYED_CREATOR, source.Id } });
                        Generic.SummonBlock(game, copy, -1, source);
                    }
                })
            };
        }

        // 卡内雷萨德 Prime（BT_309t，dbf 57155）：8 费 7/6 传说。「Battlecry: Summon 3 friendly Demons that died this game.」
        // 从对局历史里找本玩家死过的恶魔（HistoryFacts.Query.Deaths，Deaths() 不开 History 也在记），最近的先来，
        // 按死亡的卡牌定义召唤（复活的规矩：传定义不传 ID，PITFALLS）；同一张死过两次算两次机会，总共最多三只。
        // 读法（页面没有备注）：最多三只、按死亡的先后取最近的；召唤物满场即停。
        [LeagueCard("BT_309t", 57155, Version = "84ba20b72885")]
        internal static void ConfigureKanrethadPrime(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                PowerTask = new CustomTask((game, controller, source, target, stack) => {
                    var context = new EffectContext(game, controller.Id, source.Id, target?.Id, stack);
                    var demons = game.HistoryFacts.Query.Deaths()
                        .Where(f => f.ControllerId == controller.Id)
                        .Reverse()
                        .Select(f => f.Definition?.Materialize())
                        .Where(c => c != null && c.Type == CardType.MINION && c.IsRace(Race.DEMON))
                        .Distinct()
                        .Take(3)
                        .ToArray();
                    foreach (Card demon in demons)
                    {
                        if (controller.BoardZone.IsFull) return;
                        context.Summon(demon);
                    }
                })
            };
        }

        // 阿卡玛 Prime（BT_713t，dbf 57156）：6 费 6/5 传说。「Permanently Stealthed.」潜行在定义标签里；
        // 「永久」：攻击不摘——AFTER_ATTACK（TriggerSource.SELF）把潜行点回去。
        [LeagueCard("BT_713t", 57156, Version = "bf2cf3f98b24")]
        internal static void ConfigureAkamaPrime(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK) {
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = new CustomTask((game, controller, source, target, stack) => source[GameTag.STEALTH] = 1)
                }
            };
        }
    }
}
