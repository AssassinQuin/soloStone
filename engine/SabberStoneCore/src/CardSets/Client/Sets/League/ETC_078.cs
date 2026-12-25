using SabberStoneCore.Actions;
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
    /// MC布林顿（ETC_078，dbf 90603）：5 费 5/5 机械传说随从。
    /// 卡面文本「战吼：双方玩家各装备一把1/2的麦克风。你对手的麦克风使其受到的所有伤害增加1点！」。
    /// 规则出处（Hearthstone Wiki 的 MC Blingtron 页，2026-12-20 下载原页读过）：页面没有备注一节，
    /// 按卡面文本实现；卡面的关联牌列的是黄金麦克风（ETC_078t2，dbf 96957，卡面无文本）和破损的麦克风
    /// （ETC_078t，dbf 94858，卡面「Your hero takes 1 additional damage from all sources.」）。
    /// 读法：加伤害的是「你对手的麦克风」，所以诅咒只挂在破损的麦克风上，自己拿的是无文本的黄金麦克风。
    /// 诅咒实现：PREDAMAGE 触发器写在武器卡自己的 Power.Trigger 上（伤害加 1 照虚触侍从 SW_446 的写法，
    /// 0 点伤害不加）——WeaponTask 装备时激活、Hero.ClearWeapon 摘除，麦克风在装备着才加伤害，
    /// 换掉/砍坏即失效（零售日志里的 ETC_078e2 附魔形态不走：它如果常驻在英雄上，武器离手也生效，与武器文本相悖）。
    /// 已有武器时装备是替换（引擎 Hero.AddWeapon 的既有口径：旧武器进墓地并触发亡语）。
    /// 两把麦克风是运行时构造的定义（联赛 facts 没有这两行，行落地后换正规登记；REV_316 的先例）。
    /// </summary>
    internal static class MCBlingtron
    {
        private const string BrokenMicId = "ETC_078t";
        private const int BrokenMicDbfId = 94858;
        private const string GoldenMicId = "ETC_078t2";
        private const int GoldenMicDbfId = 96957;

        [LeagueCard("ETC_078", 90603, Version = "af361a019664")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask(EquipMicrophones) };
        }

        private static void EquipMicrophones(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            Equip(controller, GoldenMic);
            Equip(controller.Opponent, BrokenMic);
        }

        // REV_316 的直装口径：光环/触发器先激活再进英雄（走 WeaponTask 装备路径的同一段）。
        private static void Equip(Controller controller, Card micCard)
        {
            if (!(Entity.FromCard(controller, micCard) is Weapon weapon)) return;
            weapon.Card.Power?.Aura?.Activate(weapon);
            weapon.Card.Power?.Trigger?.Activate(weapon);
            controller.Hero.AddWeapon(weapon);
        }

        private static Card BuildMicCard(string id, int dbfId, string name, string text, Power power = null)
        {
            var raw = new System.Collections.Generic.List<Tag> {
                new Tag(GameTag.CARDTYPE, (int)CardType.WEAPON),
                new Tag(GameTag.COLLECTIBLE, 0),
                new Tag(GameTag.ELITE, 1),
                new Tag(GameTag.CARDNAME, name),
                new Tag(GameTag.COST, 1),
                new Tag(GameTag.ATK, 1),
                new Tag(GameTag.HEALTH, 2),
                new Tag(GameTag.DURABILITY, 2),
            };
            if (text != null) raw.Add(new Tag(GameTag.CARDTEXT, text));
            var card = new Card(id, dbfId, raw.ToArray(), new System.Collections.Generic.Dictionary<PlayReq, int>(),
                System.Array.Empty<string>(), System.Array.Empty<Tag>());
            card.Power = power;
            card.Implemented = true;
            return card;
        }

        // 破损的麦克风（ETC_078t，dbf 94858）：1 费 1/2 武器，装备着的英雄受到的所有伤害加 1。
        private static Card _brokenMic;
        private static Card BrokenMic => _brokenMic ??= BuildMicCard(BrokenMicId, BrokenMicDbfId, "Broken Microphone",
            "Your hero takes 1 additional damage from all sources.",
            new Power { Trigger = new Trigger(TriggerType.PREDAMAGE) {
                TriggerSource = TriggerSource.HERO,
                Condition = new SelfCondition(p => p.Game.CurrentEventData.EventNumber > 0),
                FastExecution = true,
                SingleTask = new CustomTask((g, c, s, t, stack) => {
                    g.CurrentEventData.EventNumber = DamageArithmetic.Add(g.CurrentEventData.EventNumber, 1);
                })
            } });

        // 黄金麦克风（ETC_078t2，dbf 96957）：1 费 1/2 武器，卡面无文本。
        private static Card _goldenMic;
        private static Card GoldenMic => _goldenMic ??= BuildMicCard(GoldenMicId, GoldenMicDbfId, "Golden Microphone", null);
    }
}
