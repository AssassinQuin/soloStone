using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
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
    /// 天才米米尔隆（TTN_920，dbf 97078）：3 费 2/5 机械传说随从。
    /// 卡面文本「在你使用一张机械牌后，随机获取一张米米尔隆的小工具。」。
    /// 规则出处（Hearthstone Wiki 的 Mimiron, the Mastermind 页，2026-12-20 下载原页读过）：页面没有备注一节，
    /// 按卡面文本实现；卡面机制标签 Generate + 「Triggered effect - after you play a minion」，关联牌列了
    /// 6 张小工具（TTN_920t5..t10，dbf 97690..97695）——零售卡表里 TTN_920t4 不存在，池子就是这 6 张。
    /// 读法：AFTER_PLAY_MINION 触发器（打完整个出牌块、战吼结算完之后发，sender 是刚打出的随从），
    /// 机械判 SelfCondition.IsMech 族口径（卡表 CARDRACE），从 6 张小工具里等概率取一张进手（手牌满烧掉）。
    /// 「本方打出的机械」包括机械衍生牌；效果打出的随从（召唤）不算「使用」。
    /// 小工具是运行时构造的定义（联赛 facts 没有这 6 行，行落地后换正规登记；REV_316 的先例）：
    /// 冷却液 TTN_920t5（0 费，你打出的下一张牌本回合费用减 2：附魔 TTN_920e2 手牌光环 +
    /// PLAY_CARD 打出第一张牌撤掉 + TAG_ONE_TURN_EFFECT 回合结束自动失效）；隐形力场 TTN_920t6
    /// （1 费，友方随从 +3 攻击并获得潜行直到你的下个回合：永久附魔 TTN_920e1 + TTN_920t6e1
    /// 下回合开始撤）；交换 TTN_920t7（1 费，两个随从互换属性——引擎单目标，只指定一个，
    /// 另一个从其余随从里随机挑，声明的近似；互换走 SwapAttackHealthTask 的 SET 效果写法，
    /// 历史记 TTN_920t7e）；喇叭 TTN_920t8（1 费，一个随从获得嘲讽与圣盾，ApplyEffectTask）；
    /// 倒带器 TTN_920t9（1 费，一个随从移回拥有者的手牌，Generic.ReturnToHandBlock）；
    /// 利刃 TTN_920t10（1 费，造成 3 点伤害——无目标即引擎口径随机敌人，RandomTask 取 ENEMIES，
    /// 卡面 $3 的法术伤害口径照行）。支持的附魔（TTN_920e1/e2/t6e1/t7e）同样运行时构造。
    /// </summary>
    internal static class MimirontheMastermind
    {
        [LeagueCard("TTN_920", 97078, Version = "cd6c08d780ee")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                // 战吼位补刀：打出本体自己（本体也是机械）时给 gadget。AFTER_PLAY_MINION 的序列验证
                // （PlayMinionCore 开头）发生在触发实例重激活之前——打出自己时 HAND 触发被 zone 转换
                // Remove、PLAY 新实例错过这次验证（Zone.cs 无差别 ActivatedTrigger?.Remove()），事件
                // 对它不 fire；战吼位在同序列里直接给，事件触发的新实例恰好不重复。
                PowerTask = new CustomTask((g, c, s, t, stack) => GiveGadget(g, c, s, (IPlayable)s, stack)),
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask(GiveGadget)
                }
            };
        }

        private static void GiveGadget(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is Minion played) || !played.Card.IsRace(Race.MECHANICAL)) return;
            Card gadget = Gadgets[g.Random.Next(Gadgets.Length)];
            var copy = Entity.FromCard(c, gadget,
                new EntityData { [GameTag.CREATOR] = s.Id, [GameTag.DISPLAYED_CREATOR] = s.Id }, c.SetasideZone);
            Generic.AddHandPhase(c, copy);
        }

        // 小工具池：零售卡表 6 张（TTN_920t5..t10），等概率随机。
        private static Card[] _gadgets;
        private static Card[] Gadgets => _gadgets ??= new[] { Coolant, Cloakfield, Switch, Horn, Rewinder, Blades };

        private static Card BuildSpellCard(string id, int dbfId, string name, int cost, string text,
            Dictionary<PlayReq, int> requirements = null, Power power = null)
        {
            var raw = new List<Tag> {
                new Tag(GameTag.CARDTYPE, (int)CardType.SPELL),
                new Tag(GameTag.COLLECTIBLE, 0),
                new Tag(GameTag.CARDNAME, name),
                new Tag(GameTag.COST, cost),
                new Tag(GameTag.CARDTEXT, text),
            };
            var card = new Card(id, dbfId, raw.ToArray(), requirements ?? new Dictionary<PlayReq, int>(),
                Array.Empty<string>(), Array.Empty<Tag>());
            card.Power = power;
            card.Implemented = true;
            return card;
        }

        private static Card BuildEnchantCard(string id, int dbfId, string name, string text, Power power)
        {
            var raw = new[] {
                new Tag(GameTag.CARDTYPE, (int)CardType.ENCHANTMENT),
                new Tag(GameTag.COLLECTIBLE, 0),
                new Tag(GameTag.CARDNAME, name),
                new Tag(GameTag.CARDTEXT, text),
            };
            var card = new Card(id, dbfId, raw, new Dictionary<PlayReq, int>(),
                Array.Empty<string>(), Array.Empty<Tag>());
            card.Power = power;
            card.Implemented = true;
            return card;
        }

        // 冷却液（TTN_920t5，dbf 97690）：0 费法术，「你打出的下一张牌本回合费用减 2」。
        private static Card _coolant;
        private static Card Coolant => _coolant ??= BuildSpellCard("TTN_920t5", 97690, "Mimiron's Coolant", 0,
            "The next card you play this turn costs (2) less.",
            power: new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                Generic.AddEnchantmentBlock(g, CooledDown, (IPlayable)s, c)) });

        // 冷却完毕（TTN_920e2，dbf 97715）：手牌费用光环减 2；打出第一张牌（本方）时撤掉；
        // 卡牌带 TAG_ONE_TURN_EFFECT，回合结束引擎自动收走（本回合口径）。
        private static Card _cooledDown;
        private static Card CooledDown
        {
            get
            {
                if (_cooledDown != null) return _cooledDown;
                _cooledDown = BuildEnchantCard("TTN_920e2", 97715, "Cooled Down",
                    "The next card you play this turn costs (2) less.",
                    new Power {
                        Aura = new Aura(AuraType.HAND, new Effect(GameTag.COST, EffectOperator.SUB, 2)),
                        Trigger = new Trigger(TriggerType.PLAY_CARD) {
                            TriggerSource = TriggerSource.FRIENDLY,
                            SingleTask = RemoveEnchantmentTask.Task
                        }
                    });
                _cooledDown.Tags[GameTag.TAG_ONE_TURN_EFFECT] = 1;
                return _cooledDown;
            }
        }

        // 隐形力场（TTN_920t6，dbf 97691）：1 费法术，指定一个友方随从：+3 攻击（永久），潜行到你的下个回合。
        private static readonly Dictionary<PlayReq, int> FriendlyMinionTarget = new Dictionary<PlayReq, int> {
            { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 }
        };
        private static readonly Dictionary<PlayReq, int> AnyMinionTarget = new Dictionary<PlayReq, int> {
            { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
        };

        private static Card _cloakfield;
        private static Card Cloakfield => _cloakfield ??= BuildSpellCard("TTN_920t6", 97691, "Mimiron's Cloakfield", 1,
            "Give a friendly minion +3 Attack.\nIt gains Stealth until your next turn.",
            FriendlyMinionTarget,
            new Power { PowerTask = new CustomTask(Cloak) });

        private static void Cloak(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is Minion minion)) return;
            var source = (IPlayable)s;
            Generic.AddEnchantmentBlock(g, ElementOfSurprise, source, minion);
            Generic.AddEnchantmentBlock(g, Cloaked, source, minion);
        }

        // 出其不意（TTN_920e1，dbf 97714）：+3 攻击，无失效条件（Give 口径，永久）。
        private static Card _elementOfSurprise;
        private static Card ElementOfSurprise => _elementOfSurprise ??= BuildEnchantCard("TTN_920e1", 97714,
            "Element of Surprise", "+3 Attack.",
            new Power { Enchant = new Enchant(Effects.Attack_N(3)) });

        // 已隐形（TTN_920t6e1，dbf 105053）：潜行，本方回合开始时撤掉（「直到你的下个回合」——
        // 潜行被攻击打破走引擎既有口径 HasStealth=false；附魔撤除时效果配对还原）。
        private static Card _cloaked;
        private static Card Cloaked => _cloaked ??= BuildEnchantCard("TTN_920t6e1", 105053, "Cloaked",
            "Stealthed until your next turn.",
            new Power {
                Enchant = new Enchant(Effects.StealthEff),
                Trigger = new Trigger(TriggerType.TURN_START) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    RemoveAfterTriggered = true,
                    SingleTask = RemoveEnchantmentTask.Task
                }
            });

        // 交换（TTN_920t7，dbf 97692）：1 费法术，「选两个随从，互换属性」。引擎单目标：只指定一个，
        // 另一个从两边的其余随从里随机挑（声明的近似）；互换用 SwapAttackHealthTask 的 SET 效果写法，
        // 历史附魔记 Body Swap（ScriptTag 不用：互换没有增量语义，只记事件）。
        private static Card _switch;
        private static Card Switch => _switch ??= BuildSpellCard("TTN_920t7", 97692, "Mimiron's Switch", 1,
            "Choose two minions. They swap stats.",
            AnyMinionTarget,
            new Power { PowerTask = new CustomTask(SwapStats) });

        private static void SwapStats(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is Minion primary)) return;
            var others = primary.Controller.BoardZone.Concat(primary.Controller.Opponent.BoardZone)
                .Where(m => m != primary && !m.ToBeDestroyed).ToArray();
            if (others.Length == 0) return;
            var partner = others[g.Random.Next(others.Length)];
            var source = (IPlayable)s;
            int aAtk = primary.AttackDamage, aHealth = primary.Health;
            int bAtk = partner.AttackDamage, bHealth = partner.Health;
            using (StatGainRules.Begin(primary, source, BodySwap))
            {
                ATK.Effect(EffectOperator.SET, bAtk).ApplyTo(primary);
                Health.Effect(EffectOperator.SET, bHealth).ApplyTo(primary);
            }
            using (StatGainRules.Begin(partner, source, BodySwap))
            {
                ATK.Effect(EffectOperator.SET, aAtk).ApplyTo(partner);
                Health.Effect(EffectOperator.SET, aHealth).ApplyTo(partner);
            }
            g.DeathProcessingAndAuraUpdate();
        }

        // 身体互换（TTN_920t7e，dbf 105054）：互换的历史载体（SwapAttackHealthTask 的写法）。
        private static Card _bodySwap;
        private static Card BodySwap => _bodySwap ??= BuildEnchantCard("TTN_920t7e", 105054, "Body Swap", "Swapped stats.",
            null);

        // 喇叭（TTN_920t8，dbf 97693）：1 费法术，一个随从获得嘲讽与圣盾（ApplyEffectTask 的 Give 口径）。
        private static Card _horn;
        private static Card Horn => _horn ??= BuildSpellCard("TTN_920t8", 97693, "Mimiron's Horn", 1,
            "Give a minion <b>Taunt</b> and <b>Divine Shield</b>.",
            AnyMinionTarget,
            new Power { PowerTask = new ApplyEffectTask(EntityType.TARGET, Effects.TauntEff,
                new Effect(GameTag.DIVINE_SHIELD, EffectOperator.SET, 1)) });

        // 倒带器（TTN_920t9，dbf 97694）：1 费法术，一个随从移回拥有者的手牌。
        private static Card _rewinder;
        private static Card Rewinder => _rewinder ??= BuildSpellCard("TTN_920t9", 97694, "Mimiron's Rewinder", 1,
            "Return a minion to its owner's hand.",
            AnyMinionTarget,
            new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                if (t is Minion minion) Generic.ReturnToHandBlock.Invoke(minion.Controller, minion);
            }) });

        // 利刃（TTN_920t10，dbf 97695）：1 费法术，「造成 3 点伤害」。无目标：引擎口径随机敌人
        // （RandomTask 取 ENEMIES，写法同巨型猫头鹰 AV_704）；$3 照行走法术伤害口径。
        private static Card _blades;
        private static Card Blades => _blades ??= BuildSpellCard("TTN_920t10", 97695, "Mimiron's Blades", 1,
            "Deal $3 damage.",
            power: new Power { PowerTask = ComplexTask.Create(
                new RandomTask(1, EntityType.ENEMIES),
                new DamageTask(3, EntityType.STACK, true)) });
    }
}
